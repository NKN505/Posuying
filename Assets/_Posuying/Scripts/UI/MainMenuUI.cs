using System.Collections.Generic;
using Unity.Netcode;
using Unity.Services.Multiplayer;
using UnityEngine;
using UnityEngine.UI;

// Pantalla inicial del juego: crear partida, buscar partidas abiertas,
// entrar por codigo y opciones. Se construye por codigo sobre el Canvas.
//
// Fuera de partida es el menu de inicio. Dentro, el mismo panel hace de menu de
// pausa (tecla Escape, que gestiona NetworkUI) y de opciones, para que todo
// tenga el mismo aspecto.
public class MainMenuUI : MonoBehaviour
{
    private enum Tab { Crear, Buscar, Codigo, Opciones, Cuenta, Pausa }

    // Lo que se esta mostrando: decide que pestanas y que fondo se ven
    private enum Vista { Inicio, Pausa, OpcionesEnPartida, Sala, Oculto }

    [Header("Referencias")]
    public OnlineSession onlineSession;
    public Canvas canvas;

    [Header("Fondo")]
    [Tooltip("YA NO SE USA: el fondo del menu es el mapa en directo (FondoMenu). Se deja para no perder la referencia.")]
    public Sprite background;
    [Tooltip("Oscurecido sobre el fondo, para que se lea el texto")]
    public Color backgroundTint = new Color(0f, 0f, 0f, 0.35f);
    [Tooltip("Oscurecido sobre el juego con el menu de pausa abierto")]
    public Color pauseTint = new Color(0f, 0f, 0f, 0.6f);

    [Header("Estilo")]
    public Vector2 panelSize = new Vector2(620f, 460f);
    [Tooltip("Desplazamiento del panel. Negativo lo baja, para no tapar el titulo del arte.")]
    public Vector2 panelOffset = new Vector2(0f, -150f);
    public Color panelColor = new Color(0.05f, 0.06f, 0.09f, 0.88f);
    public Color accentColor = new Color(0.55f, 0.12f, 0.12f, 1f);
    public Color buttonColor = new Color(1f, 1f, 1f, 0.14f);

    [Header("Sonido (Wwise)")]
    [Tooltip("Play_Menu_Music")]
    public AK.Wwise.Event menuMusicPlay;
    [Tooltip("Stop_Menu_Music")]
    public AK.Wwise.Event menuMusicStop;
    [Tooltip("Play_Ambience_City: suena mientras estas en partida")]
    public AK.Wwise.Event ambiencePlay;
    [Tooltip("Milisegundos de fundido al cortar el ambiente al volver al menu")]
    public int ambienceFadeOutMs = 1500;
    [Tooltip("Play_UI_Menu_Hover")]
    public AK.Wwise.Event uiHover;
    [Tooltip("Play_UI_Menu_Click")]
    public AK.Wwise.Event uiClick;
    [Tooltip("Play_UI_Menu_Start: al crear o unirse a una partida")]
    public AK.Wwise.Event uiStart;

    // Un emisor por tipo de sonido: asi el volumen de Musica de Opciones solo
    // afecta a la musica, y parar el ambiente no corta nada mas.
    private GameObject _musicEmitter;
    private GameObject _ambienceEmitter;
    private GameObject _uiEmitter;
    private bool? _wasInGame = null;      // null = aun no se ha decidido nada
    private float _appliedMaster = -1f;
    private float _appliedMusic = -1f;
    private MenuCamera _menuCamera;

    // Para que el menu de Escape pueda abrir las opciones estando en partida
    public static MainMenuUI Instance { get; private set; }
    public bool OptionsOverlayOpen { get; private set; }

    private readonly List<GameObject> _tabButtons = new List<GameObject>();

    private Vista _vista = Vista.Inicio;
    private GameObject _fondo;
    private Image _velo;
    private GameObject _quitButton;
    private Text _pauseInfo;
    private Text _pauseLock;
    private Text _pauseLockButton;

    private RectTransform _root;
    private RectTransform _content;
    private Text _status;
    private Font _font;
    private Tab _tab = Tab.Crear;
    private bool _built;

    // Formulario de creacion
    private InputField _nameInput;
    private InputField _passwordInput;
    private int _maxPlayers = 4;
    private bool _isPrivate = false;

    // Union
    private InputField _codeInput;

    // Pestana CUENTA
    private InputField _usuarioInput, _contrasenaInput;
    private Text _cuentaEstado;
    private bool _cuentaOcupada;
    private InputField _joinPasswordInput;
    private string _selectedSessionId = "";

    // Opciones
    private enum OptionsTab { General, Graficos, Audio, Controles }
    private OptionsTab _optionsTab = OptionsTab.General;

    private int _resIndex = -1;
    private bool _fullscreen = true;

    void Update()
    {
        UpdateVolumes();
        UpdateKeyCapture();
        UpdateMenuConMando();

        if (!_built)
        {
            TryBuild();
            return;
        }

        // Durante la migracion tampoco mostramos el menu: estamos "en partida",
        // solo que rehaciendo la conexion
        bool migrating = onlineSession != null && onlineSession.IsMigrating;

        bool inGame = migrating ||
                      (NetworkManager.Singleton != null &&
                       (NetworkManager.Singleton.IsClient || NetworkManager.Singleton.IsServer));

        // Fuera de partida, el menu de inicio. Dentro, la pausa (Escape) o las
        // opciones abiertas desde ella; el resto del tiempo, oculto.
        if (!inGame) OptionsOverlayOpen = false;   // no arrastrarla a la siguiente partida

        Vista vista = !inGame ? Vista.Inicio
                    : migrating ? Vista.Oculto
                    : OptionsOverlayOpen ? Vista.OpcionesEnPartida
                    : NetworkUI.MenuOpen ? Vista.Pausa
                    : (SalaEspera.Instance != null && SalaEspera.Instance.Visible) ? Vista.Sala
                    : Vista.Oculto;

        UpdateMenuAudio(inGame);

        if (vista != _vista)
        {
            Vista antes = _vista;
            _vista = vista;
            _root.gameObject.SetActive(vista != Vista.Oculto);

            bool inicio = vista == Vista.Inicio;
            // El fondo del menu (mapa en directo, vineta, grano) solo fuera de partida
            if (_fondo != null) _fondo.SetActive(inicio);
            // En la sala no hay velo: se ve a los jugadores tal cual
            if (_velo != null) _velo.color = inicio || vista == Vista.Sala ? Color.clear : pauseTint;
            if (_panel != null) _panel.gameObject.SetActive(vista != Vista.Sala);
            if (_sala != null) _sala.gameObject.SetActive(vista == Vista.Sala);
            if (_marca != null) _marca.gameObject.SetActive(inicio);
            if (_nav != null) _nav.gameObject.SetActive(inicio);
            if (_pie != null) _pie.gameObject.SetActive(inicio);
            if (_pulsa != null) _pulsa.gameObject.SetActive(inicio);
            // SALIR cierra el juego entero: en partida se sale desde la pausa
            if (_quitButton != null) _quitButton.SetActive(inicio && Plataforma.PuedeSalir);
            if (_status != null && !inicio) _status.text = "";
            ColocarPanel(inicio);
            OcultarHud(inicio);

            if (inicio)
            {
                ShowTab(Tab.Crear);
                CerrarPanel(true);
                _navDesde = Time.unscaledTime;
                // Vuelta de una partida: entra desde negro, no de golpe
                if (antes != Vista.Inicio) Fundido.DesdeNegro(1.2f);
            }
            else if (vista == Vista.Pausa) ShowTab(Tab.Pausa);
            else if (vista == Vista.OpcionesEnPartida) ShowTab(Tab.Opciones);
        }

        if (vista == Vista.Pausa) UpdatePauseTexts();
        if (vista == Vista.Sala) UpdateSala();

        if (!inGame && _status != null && onlineSession != null)
            _status.text = onlineSession.Busy ? onlineSession.Status + "…" : onlineSession.Status;

        AtenderPantallaTitulo();
        AtenderAtras();
        AtenderEntrada();
        AnimarMenu();
    }

    // El HUD de partida (estamina, inventario, vida) vive en el mismo Canvas y en el
    // menu de inicio asomaba por debajo. Se esconde fuera de partida.
    private static readonly string[] PiezasHud = { "FondoEstamina", "BarraEstamina", "HotBar", "InventoryHUD", "TextoVIda" };
    private readonly List<GameObject> _hudOculto = new List<GameObject>();

    private void OcultarHud(bool ocultar)
    {
        if (canvas == null) return;
        if (ocultar)
        {
            foreach (string nombre in PiezasHud)
            {
                Transform pieza = canvas.transform.Find(nombre);
                if (pieza == null || !pieza.gameObject.activeSelf) continue;
                pieza.gameObject.SetActive(false);
                _hudOculto.Add(pieza.gameObject);
            }
        }
        else
        {
            foreach (var pieza in _hudOculto) if (pieza != null) pieza.SetActive(true);
            _hudOculto.Clear();
        }
    }

    // ---------- Entrar en una partida: fundido a negro mientras conecta ----------

    private bool _entrando;
    private float _entrandoDesde;

    // Lo llaman los botones de crear / unirse. La pantalla va a negro; vuelve en
    // cuanto se esta dentro (la sala de espera) o si la conexion falla.
    private void EmpezarEntrada()
    {
        _entrando = true;
        _entrandoDesde = Time.unscaledTime;
        Fundido.Oscurecer(0.45f);
    }

    private void AtenderEntrada()
    {
        if (!_entrando) return;
        float pasado = Time.unscaledTime - _entrandoDesde;
        bool dentro = _vista != Vista.Inicio;
        bool fallo = !dentro && pasado > 0.6f && onlineSession != null && !onlineSession.Busy;
        if (dentro || fallo || pasado > 25f)
        {
            _entrando = false;
            Fundido.Aclarar(dentro ? 0.9f : 0.35f);
        }
    }

    void Awake()
    {
        Instance = this;
    }

    // Lo llama el menu de Escape para abrir las opciones sin salir de la partida
    public void OpenOptionsOverlay()
    {
        OptionsOverlayOpen = true;   // Update cambia la vista y monta la pestana
    }

    public void CloseOptionsOverlay()
    {
        OptionsOverlayOpen = false;
    }

    private void TryBuild()
    {
        if (onlineSession == null)
            onlineSession = FindFirstObjectByType<OnlineSession>();

        if (canvas == null)
            canvas = GetComponentInParent<Canvas>() ?? FindFirstObjectByType<Canvas>();

        if (canvas == null) return;

        _font = EstiloMenu.TextoFuente;
        BuildMenu();
        ShowTab(Tab.Crear);
        CerrarPanel(true);
        OcultarHud(true);
        _built = true;

        // La primera vez que se abre el juego: pantalla de titulo, saliendo de negro.
        // Al volver de una partida ya no se repite.
        if (!_tituloVisto)
        {
            _pantallaTitulo = true;
            _tituloDesde = Time.unscaledTime;
            Fundido.DesdeNegro(2.6f);
        }
        else
        {
            _tituloDesde = Time.unscaledTime - 10f;
            _navDesde = Time.unscaledTime;
        }
    }

    private static bool _tituloVisto;
    private bool _pantallaTitulo;
    private float _tituloDesde, _navDesde;

    // ---------- Estructura ----------

    // ---------- Disposicion (referencia 1920x1080) ----------
    //
    //   arriba a la izquierda: el logotipo
    //   a la izquierda:        la navegacion (texto, sin cajas)
    //   a la derecha:          el panel de la seccion elegida, que entra deslizandose
    //   abajo:                 version y cuenta; en medio, los avisos
    //
    // Detras se ve el mapa en directo (FondoMenu), con una vineta.
    // En partida el mismo panel, centrado, hace de menu de pausa.

    private const float Margen = 128f;
    private static readonly Vector2 PanelTam = new Vector2(660f, 490f);

    private RectTransform _marca, _nav, _pie, _pulsa;
    private CanvasGroup _marcaGrupo, _panelGrupo, _contentGrupo, _pulsaGrupo;
    private Text _tituloPanel, _pieDerecha, _pulsaTexto;
    private Image _negroFondo;
    private RawImage _grano;
    private float _granoProximo;
    private GameObject _cerrarPanel;
    private readonly List<RectTransform> _navItems = new List<RectTransform>();
    private readonly List<Vector2> _navBase = new List<Vector2>();
    private bool _panelAbierto;
    private float _panelT;            // 0 = cerrado, 1 = abierto (animado)
    private float _contenidoDesde;    // cuando empezo a entrar el contenido actual

    private void BuildMenu()
    {
        // Contenedor de todo el menu, para poder ocultarlo de golpe
        _root = NewRect("MenuPrincipal", canvas.transform, Vector2.zero);
        Estirar(_root);

        BuildBackground();
        BuildMarca();
        BuildNavegacion();

        RectTransform panel = NewRect("Panel", _root, PanelTam);
        AddImage(panel, EstiloMenu.Panel);
        _panel = panel;
        _panelGrupo = panel.gameObject.AddComponent<CanvasGroup>();

        // Filo superior: una linea tenue con un tramo corto de acento
        RectTransform filo = NewRect("Filo", panel, new Vector2(PanelTam.x, 1f));
        filo.anchoredPosition = new Vector2(0f, PanelTam.y / 2f - 0.5f);
        AddImage(filo, EstiloMenu.Linea).raycastTarget = false;
        RectTransform filoAcento = NewRect("FiloAcento", panel, new Vector2(56f, 3f));
        filoAcento.anchoredPosition = new Vector2(-PanelTam.x / 2f + 40f + 28f, PanelTam.y / 2f - 1.5f);
        AddImage(filoAcento, EstiloMenu.Acento).raycastTarget = false;

        _tituloPanel = Label("TituloPanel", "", panel, new Vector2(0f, PanelTam.y / 2f - 40f),
            new Vector2(PanelTam.x - 80f, 40f), 26, TextAnchor.MiddleLeft, EstiloMenu.Texto);
        _tituloPanel.font = EstiloMenu.Titulos;

        RectTransform separador = NewRect("Separador", panel, new Vector2(PanelTam.x - 80f, 1f));
        separador.anchoredPosition = new Vector2(0f, PanelTam.y / 2f - 68f);
        AddImage(separador, EstiloMenu.Linea).raycastTarget = false;

        // Cerrar la seccion (en el menu de inicio; tambien con Escape o el boton B)
        _cerrarPanel = Button("×", panel, new Vector2(PanelTam.x / 2f - 38f, PanelTam.y / 2f - 40f),
            new Vector2(36f, 36f), () => CerrarPanel(false)).gameObject;
        var cerrarTexto = _cerrarPanel.GetComponentInChildren<Text>();
        if (cerrarTexto != null) { cerrarTexto.resizeTextMaxSize = 26; cerrarTexto.fontSize = 26; }
        // Sin caja ni subrayado: solo la cruz, que se ilumina al pasar por encima
        var cerrarEstilo = _cerrarPanel.GetComponent<BotonMenu>();
        cerrarEstilo.estilo = BotonMenu.Estilo.Navegacion;
        cerrarEstilo.fondo.color = new Color(0f, 0f, 0f, 0f);
        cerrarEstilo.fondo = null;
        if (cerrarEstilo.linea != null) Destroy(cerrarEstilo.linea.gameObject);
        cerrarEstilo.linea = null;

        _content = NewRect("Contenido", panel, new Vector2(580f, 354f));
        _content.anchoredPosition = new Vector2(0f, PanelTam.y / 2f - 80f - 177f);
        _contentGrupo = _content.gameObject.AddComponent<CanvasGroup>();

        BuildSala();
        BuildPie();
        ColocarPanel(true);
    }

    private static void Estirar(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    // Ancla y pivote en el mismo punto (p. ej. (0,0) = esquina inferior izquierda)
    private static void Anclar(RectTransform rt, Vector2 punto, Vector2 pos)
    {
        rt.anchorMin = rt.anchorMax = punto;
        rt.pivot = punto;
        rt.anchoredPosition = pos;
    }

    private void BuildMarca()
    {
        _marca = NewRect("Marca", _root, new Vector2(1000f, 190f));
        Anclar(_marca, new Vector2(0f, 1f), new Vector2(Margen, -104f));
        _marcaGrupo = _marca.gameObject.AddComponent<CanvasGroup>();
        _marcaGrupo.blocksRaycasts = false;

        Text logo = Label("Logotipo", EstiloMenu.Espaciado("POSUYING"), _marca, new Vector2(0f, 42f),
            new Vector2(1000f, 112f), 96, TextAnchor.MiddleLeft, EstiloMenu.Texto);
        logo.font = EstiloMenu.Titulos;
        var sombra = logo.gameObject.AddComponent<Shadow>();
        sombra.effectColor = new Color(0f, 0f, 0f, 0.55f);
        sombra.effectDistance = new Vector2(2f, -3f);

        RectTransform raya = NewRect("Raya", _marca, new Vector2(72f, 3f));
        raya.anchoredPosition = new Vector2(-500f + 36f + 4f, -22f);
        AddImage(raya, EstiloMenu.Acento).raycastTarget = false;

        Text lema = Label("Lema", "El despertar de la maldición", _marca, new Vector2(4f, -54f),
            new Vector2(1000f, 32f), 22, TextAnchor.MiddleLeft, EstiloMenu.TextoSuave);
        lema.fontStyle = FontStyle.Italic;

        // Pantalla de titulo: el aviso para empezar, abajo en el centro
        _pulsa = NewRect("Pulsa", _root, new Vector2(900f, 40f));
        Anclar(_pulsa, new Vector2(0.5f, 0f), new Vector2(0f, 150f));
        _pulsaGrupo = _pulsa.gameObject.AddComponent<CanvasGroup>();
        _pulsaGrupo.blocksRaycasts = false;
        _pulsaTexto = Label("Texto", Plataforma.Tactil ? "TOCA LA PANTALLA PARA EMPEZAR" : "PULSA CUALQUIER TECLA",
            _pulsa, Vector2.zero, new Vector2(900f, 40f), 18, TextAnchor.MiddleCenter, EstiloMenu.TextoSuave);
        _pulsaTexto.font = EstiloMenu.Titulos;
    }

    private void BuildNavegacion()
    {
        _nav = NewRect("Navegacion", _root, new Vector2(440f, 460f));
        // La barra de acento de cada opcion queda justo en el margen
        Anclar(_nav, new Vector2(0f, 0.5f), new Vector2(Margen - 24f, -70f));

        string[] nombres = { "Crear partida", "Buscar partida", "Unirse con código", "Opciones", "Cuenta" };
        float y = 160f;
        for (int i = 0; i < nombres.Length; i++)
        {
            Tab tab = (Tab)i;
            Button b = NavItem(nombres[i].ToUpperInvariant(), new Vector2(0f, y), () => AbrirPestana(tab));
            _tabButtons.Add(b.gameObject);
            y -= 52f;
        }

        y -= 26f;
        _quitButton = NavItem("SALIR", new Vector2(0f, y), QuitGame).gameObject;
        _quitButton.SetActive(Plataforma.PuedeSalir);
    }

    // Opcion de la navegacion: solo texto. Al pasar por encima se ilumina, se desplaza
    // un poco y aparece una barra de acento a la izquierda (BotonMenu).
    private Button NavItem(string texto, Vector2 pos, UnityEngine.Events.UnityAction accion)
    {
        const float ancho = 440f, alto = 48f;
        RectTransform rt = NewRect("Nav_" + texto, _nav, new Vector2(ancho, alto));
        rt.anchoredPosition = pos;
        Image zona = AddImage(rt, new Color(0f, 0f, 0f, 0f));   // zona de clic

        Button b = rt.gameObject.AddComponent<Button>();
        b.transition = Selectable.Transition.None;
        b.targetGraphic = zona;
        b.onClick.AddListener(accion);
        b.onClick.AddListener(PlayClick);
        rt.gameObject.AddComponent<UIHoverSound>().onEnter = PlayHover;

        RectTransform barra = NewRect("Barra", rt, new Vector2(3f, 26f));
        barra.anchoredPosition = new Vector2(-ancho / 2f + 1.5f, 0f);
        AddImage(barra, EstiloMenu.Acento).raycastTarget = false;
        barra.localScale = new Vector3(1f, 0f, 1f);

        RectTransform mover = NewRect("Mover", rt, new Vector2(ancho - 24f, alto));
        mover.anchoredPosition = new Vector2(12f, 0f);
        Text t = Label("Texto", texto, mover, Vector2.zero, new Vector2(ancho - 24f, alto), 23,
            TextAnchor.MiddleLeft, EstiloMenu.TextoSuave);
        t.font = EstiloMenu.Titulos;

        var bm = rt.gameObject.AddComponent<BotonMenu>();
        bm.estilo = BotonMenu.Estilo.Navegacion;
        bm.texto = t;
        bm.linea = barra;
        bm.desplazable = mover;

        rt.gameObject.AddComponent<CanvasGroup>();
        _navItems.Add(rt);
        _navBase.Add(pos);
        return b;
    }

    private void BuildPie()
    {
        _pie = NewRect("Pie", _root, Vector2.zero);
        Estirar(_pie);

        Text izquierda = Label("Versión", "", _pie, Vector2.zero, new Vector2(800f, 24f), 14,
            TextAnchor.MiddleLeft, EstiloMenu.TextoTenue);
        Anclar(izquierda.rectTransform, Vector2.zero, new Vector2(Margen, 52f));
        izquierda.text = "Versión " + Plataforma.Version + "   ·   build " + Plataforma.Huella + "   ·   " + Plataforma.Nombre;

        _pieDerecha = Label("Cuenta", "", _pie, Vector2.zero, new Vector2(800f, 24f), 14,
            TextAnchor.MiddleRight, EstiloMenu.TextoSuave);
        Anclar(_pieDerecha.rectTransform, new Vector2(1f, 0f), new Vector2(-Margen, 52f));

        // Avisos (conectando, errores...): abajo en el centro, fuera del panel
        _status = Label("Estado", "", _root, Vector2.zero, new Vector2(1100f, 28f), 15,
            TextAnchor.MiddleCenter, EstiloMenu.Texto);
        Anclar(_status.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 98f));
    }

    private void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;   // en el editor, salir del Play
#else
        Application.Quit();
#endif
    }

    private void BuildBackground()
    {
        // Encima del mapa en directo: oscuro a la izquierda (para leer el menu), vineta
        // y el fundido entre planos
        RectTransform fondo = NewRect("Fondo", _root, Vector2.zero);
        Estirar(fondo);
        _fondo = fondo.gameObject;

        Capa(fondo, "Degradado", EstiloMenu.DegradadoIzquierda, Color.white);
        Capa(fondo, "Vineta", EstiloMenu.Vineta, Color.white);

        RectTransform negro = NewRect("FundidoPlanos", fondo, Vector2.zero);
        Estirar(negro);
        _negroFondo = AddImage(negro, new Color(0.01f, 0.012f, 0.016f, 1f));
        _negroFondo.raycastTarget = false;

        // Grano de pelicula, muy ligero (se mueve a 24 imagenes por segundo, como el cine)
        _grano = Capa(fondo, "Grano", EstiloMenu.Grano, new Color(1f, 1f, 1f, 0.07f));

        // Velo oscuro sobre el juego con la pausa abierta
        RectTransform tint = NewRect("Velo", _root, Vector2.zero);
        Estirar(tint);
        _velo = AddImage(tint, Color.clear);
        _velo.raycastTarget = false;
    }

    private RawImage Capa(RectTransform padre, string nombre, Texture textura, Color color)
    {
        RectTransform rt = NewRect(nombre, padre, Vector2.zero);
        Estirar(rt);
        RawImage img = rt.gameObject.AddComponent<RawImage>();
        img.texture = textura;
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    // ---------- Panel: abrir, cerrar, colocar ----------

    private static string TituloDe(Tab tab)
    {
        switch (tab)
        {
            case Tab.Crear: return "CREAR PARTIDA";
            case Tab.Buscar: return "BUSCAR PARTIDA";
            case Tab.Codigo: return "UNIRSE CON CÓDIGO";
            case Tab.Opciones: return "OPCIONES";
            case Tab.Cuenta: return "CUENTA";
            default: return "PAUSA";
        }
    }

    // Desde la navegacion: abre el panel con esa seccion (o lo cierra si ya estaba abierta)
    private void AbrirPestana(Tab tab)
    {
        if (_vista == Vista.Inicio && _panelAbierto && _tab == tab) { CerrarPanel(false); return; }
        _panelAbierto = true;
        ShowTab(tab);
    }

    private void CerrarPanel(bool alInstante)
    {
        if (_vista != Vista.Inicio) return;   // en la pausa el panel siempre esta
        _panelAbierto = false;
        if (alInstante) _panelT = 0f;
        MarcarNavegacion();

        // Con el mando, la seleccion vuelve a la opcion de la navegacion
        var es = UnityEngine.EventSystems.EventSystem.current;
        if (es != null && Controles.UsandoMando && (int)_tab < _tabButtons.Count && _tabButtons[(int)_tab] != null)
            es.SetSelectedGameObject(_tabButtons[(int)_tab]);
    }

    private void MarcarNavegacion()
    {
        for (int i = 0; i < _tabButtons.Count; i++)
        {
            var bm = _tabButtons[i] != null ? _tabButtons[i].GetComponent<BotonMenu>() : null;
            if (bm != null) bm.Marcado = _vista == Vista.Inicio && _panelAbierto && i == (int)_tab;
        }
    }

    // A la derecha en el menu de inicio; centrado en la pausa
    private void ColocarPanel(bool inicio)
    {
        if (_panel == null) return;
        if (inicio)
        {
            Anclar(_panel, new Vector2(1f, 0.5f), new Vector2(-Margen, -36f));
        }
        else
        {
            Anclar(_panel, new Vector2(0.5f, 0.5f), Vector2.zero);
            _panelAbierto = true;
            _panelT = 1f;
        }
        if (_cerrarPanel != null) _cerrarPanel.SetActive(inicio);
    }

    private void ShowTab(Tab tab)
    {
        // En partida solo tienen sentido la pausa y las opciones: crear o buscar
        // otra partida desde aqui no aplica
        bool enPartida = _vista != Vista.Inicio;
        if (enPartida && tab != Tab.Pausa) tab = Tab.Opciones;

        // Solo se anima al cambiar de seccion (no cuando la misma se repinta sola)
        if (tab != _tab || _contenidoDesde <= 0f) _contenidoDesde = Time.unscaledTime;
        _tab = tab;

        if (_tituloPanel != null) _tituloPanel.text = TituloDe(tab);
        MarcarNavegacion();

        foreach (Transform child in _content)
            Destroy(child.gameObject);

        switch (tab)
        {
            case Tab.Crear: BuildCreateTab(); break;
            case Tab.Buscar: BuildBrowseTab(); break;
            case Tab.Codigo: BuildCodeTab(); break;
            case Tab.Opciones: BuildOptionsTab(); break;
            case Tab.Cuenta: BuildAccountTab(); break;
            case Tab.Pausa: BuildPauseTab(); break;
        }
    }

    // ---------- Animaciones del menu (cada fotograma) ----------

    private void AnimarMenu()
    {
        float ahora = Time.unscaledTime;
        bool inicio = _vista == Vista.Inicio;

        // Fondo: el fundido entre planos del mapa y el grano
        if (inicio && _negroFondo != null)
            _negroFondo.color = new Color(0.01f, 0.012f, 0.016f, FondoMenu.Oscuridad);
        if (inicio && _grano != null && ahora >= _granoProximo)
        {
            _granoProximo = ahora + 1f / 24f;
            _grano.uvRect = new Rect(Random.value, Random.value, Screen.width / 512f, Screen.height / 512f);
        }

        // Logotipo: aparece despacio al arrancar
        if (_marcaGrupo != null)
        {
            float k = EstiloMenu.Frenada((ahora - _tituloDesde - 0.9f) / 1.6f);
            _marcaGrupo.alpha = k;
            _marca.anchoredPosition = new Vector2(Margen, -104f - (1f - k) * 14f);
        }

        // Pantalla de titulo: "pulsa cualquier tecla", que respira
        if (_pulsaGrupo != null)
        {
            bool ver = inicio && _pantallaTitulo && ahora - _tituloDesde > 2.4f;
            float objetivo = ver ? 0.55f + 0.35f * Mathf.Sin((ahora - _tituloDesde) * 2.2f) : 0f;
            _pulsaGrupo.alpha = Mathf.MoveTowards(_pulsaGrupo.alpha, Mathf.Max(0f, objetivo), Time.unscaledDeltaTime * 3f);
        }

        // Navegacion: entra opcion a opcion
        for (int i = 0; i < _navItems.Count; i++)
        {
            var item = _navItems[i];
            if (item == null) continue;
            float k = _pantallaTitulo ? 0f : EstiloMenu.Frenada((ahora - _navDesde - i * 0.06f) / 0.45f);
            var g = item.GetComponent<CanvasGroup>();
            g.alpha = k;
            g.blocksRaycasts = k > 0.9f;
            item.anchoredPosition = _navBase[i] + new Vector2(-(1f - k) * 26f, 0f);
        }

        // Panel: entra desde la derecha; su contenido aparece con un fundido corto
        if (_panelGrupo != null)
        {
            float objetivo = !inicio || (_panelAbierto && !_pantallaTitulo) ? 1f : 0f;
            _panelT = Mathf.MoveTowards(_panelT, objetivo, Time.unscaledDeltaTime * (objetivo > _panelT ? 4.5f : 6f));
            float k = EstiloMenu.Frenada(_panelT);
            _panelGrupo.alpha = k;
            _panelGrupo.blocksRaycasts = _panelT > 0.6f;
            _panelGrupo.interactable = _panelT > 0.6f;
            if (inicio) _panel.anchoredPosition = new Vector2(-Margen + (1f - k) * 48f, -36f);
        }
        if (_contentGrupo != null)
            _contentGrupo.alpha = EstiloMenu.Frenada((ahora - _contenidoDesde) / 0.28f);

        // Pie: quien ha iniciado sesion
        if (inicio && _pieDerecha != null)
            _pieDerecha.text = Cuenta.Conectada ? "Sesión iniciada como " + Cuenta.Usuario
                             : Cuenta.Obligatoria ? "Sin sesión · entra en Cuenta para jugar online"
                             : "Sin sesión · modo de pruebas";
    }

    // Pantalla de titulo: cualquier tecla, clic, toque o boton del mando la cierra
    private void AtenderPantallaTitulo()
    {
        if (!_pantallaTitulo || _vista != Vista.Inicio) return;
        if (Time.unscaledTime - _tituloDesde < 1.2f) return;   // que de tiempo a ver el logotipo

        bool pulsado = UnityEngine.Input.anyKeyDown || UnityEngine.Input.touchCount > 0 ||
                       Controles.AlgunBotonPulsado(out _);
        if (!pulsado) return;

        _pantallaTitulo = false;
        _tituloVisto = true;
        _navDesde = Time.unscaledTime;
        PostUI(uiClick);
    }

    // Escape (o el boton B del mando) cierra la seccion abierta y vuelve a la navegacion
    private void AtenderAtras()
    {
        if (_vista != Vista.Inicio || _pantallaTitulo || !_panelAbierto || CapturingKey) return;
        if (UnityEngine.Input.GetKeyDown(KeyCode.Escape) || Controles.BotonPulsado(BotonMando.Este))
            CerrarPanel(false);
    }

    // ---------- SALA DE ESPERA ----------
    // Solo los botones y los textos: a los jugadores se les ve en 3D detras
    // (los coloca y los enfoca SalaEspera). Por eso aqui no hay panel central,
    // solo un titulo arriba y una barra abajo.

    private RectTransform _panel;
    private RectTransform _sala;
    private Text _salaTitulo, _salaSubtitulo, _salaCodigo, _salaAviso, _salaBotonTexto;
    private GameObject _salaBoton, _salaCopiar;
    private Button _salaBotonComp;
    private BotonMenu _salaBotonEstilo;

    private void BuildSala()
    {
        _sala = NewRect("Sala", _root, Vector2.zero);
        _sala.anchorMin = Vector2.zero;
        _sala.anchorMax = Vector2.one;
        _sala.offsetMin = Vector2.zero;
        _sala.offsetMax = Vector2.zero;
        _sala.gameObject.SetActive(false);

        // Arriba: titulo y cuantos sois
        RectTransform arriba = NewRect("Arriba", _sala, new Vector2(900f, 110f));
        arriba.anchorMin = arriba.anchorMax = new Vector2(0.5f, 1f);
        arriba.anchoredPosition = new Vector2(0f, -110f);
        _salaTitulo = Label("Titulo", "SALA DE ESPERA", arriba, new Vector2(0f, 22f), new Vector2(900f, 56f),
            40, TextAnchor.MiddleCenter, Color.white);
        _salaSubtitulo = Label("Subtitulo", "", arriba, new Vector2(0f, -26f), new Vector2(900f, 30f),
            18, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.8f));

        // Abajo: codigo, boton principal y salir
        RectTransform barra = NewRect("Barra", _sala, new Vector2(820f, 132f));
        barra.anchorMin = barra.anchorMax = new Vector2(0.5f, 0f);
        barra.anchoredPosition = new Vector2(0f, 120f);
        AddImage(barra, EstiloMenu.Panel);

        _salaCodigo = Label("Código", "", barra, new Vector2(-270f, 30f), new Vector2(240f, 30f),
            18, TextAnchor.MiddleCenter, Color.white);
        _salaCopiar = Button("Copiar código", barra, new Vector2(-270f, -6f), new Vector2(170f, 28f), () =>
        {
            if (onlineSession != null) Portapapeles.Copiar(onlineSession.JoinCode);
        }).gameObject;

        Button principal = Button("LISTO", barra, new Vector2(0f, 14f), new Vector2(280f, 60f), PulsarBotonSala, accentColor);
        _salaBoton = principal.gameObject;
        _salaBotonComp = principal;
        _salaBotonEstilo = principal.GetComponent<BotonMenu>();
        _salaBotonTexto = principal.GetComponentInChildren<Text>();
        _salaBotonTexto.resizeTextMaxSize = 24;
        _salaBotonTexto.fontSize = 24;

        Button("SALIR DE LA SALA", barra, new Vector2(270f, 14f), new Vector2(190f, 36f),
            NetworkUI.LeaveGame, new Color(0.35f, 0.1f, 0.1f, 1f));

        _salaAviso = Label("Aviso", "", barra, new Vector2(0f, -44f), new Vector2(780f, 26f),
            14, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.75f));

        // Encima de la barra: el color del uniforme, un cuadrado por opcion
        int n = AspectoJugador.Opciones.Length;
        _salaColores = NewRect("Colores", _sala, new Vector2(120f + n * 40f, 44f));
        _salaColores.anchorMin = _salaColores.anchorMax = new Vector2(0.5f, 0f);
        _salaColores.anchoredPosition = new Vector2(0f, 214f);
        AddImage(_salaColores, EstiloMenu.Panel);
        Label("Rotulo", "UNIFORME", _salaColores, new Vector2(-n * 20f, 0f), new Vector2(110f, 30f),
            14, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.8f));

        _salaMarcos = new Image[n];
        for (int i = 0; i < n; i++)
        {
            int indice = i;
            float x = 60f - n * 20f + i * 40f + 20f;

            // Marco (se ilumina en el elegido) con el color dentro
            RectTransform marco = NewRect("Marco" + i, _salaColores, new Vector2(34f, 34f));
            marco.anchoredPosition = new Vector2(x, 0f);
            _salaMarcos[i] = AddImage(marco, buttonColor);
            _salaMarcos[i].raycastTarget = false;

            Button muestra = Button("", _salaColores, new Vector2(x, 0f), new Vector2(26f, 26f), () =>
            {
                var yo = NetworkPlayer.LocalPlayer;
                var aspecto = yo != null ? yo.GetComponent<AspectoJugador>() : null;
                if (aspecto != null) aspecto.Elegir(indice);
                else PlayerProfile.ColorIndex = indice;
            }, AspectoJugador.Opciones[i].color);
            // Los botones del menu tintan al pasar el raton: aqui el color es el dato
            var colores = muestra.colors;
            colores.highlightedColor = Color.white;
            colores.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
            muestra.colors = colores;
        }
    }

    private RectTransform _salaColores;
    private Image[] _salaMarcos;

    private void PulsarBotonSala()
    {
        var sala = SalaEspera.Instance;
        if (sala == null || !sala.IsSpawned) return;

        if (sala.IsServer) { PostUI(uiStart); sala.Empezar(); }
        else sala.CambiarListo();
    }

    private void UpdateSala()
    {
        var sala = SalaEspera.Instance;
        if (sala == null || !sala.IsSpawned) return;

        string codigo = onlineSession != null ? onlineSession.JoinCode : "";
        _salaCodigo.text = string.IsNullOrEmpty(codigo) ? "Partida local" : "CÓDIGO:  " + codigo;
        _salaCopiar.SetActive(!string.IsNullOrEmpty(codigo));

        // El color elegido, marcado; sin personaje todavia no hay nada que vestir
        bool esperando = sala.EsperandoPermiso || sala.FaseActual == SalaEspera.Fase.EnJuego;
        if (_salaColores != null)
        {
            _salaColores.gameObject.SetActive(!esperando);
            var yoAspecto = NetworkPlayer.LocalPlayer != null ? NetworkPlayer.LocalPlayer.GetComponent<AspectoJugador>() : null;
            int elegido = yoAspecto != null && yoAspecto.IsSpawned ? yoAspecto.Indice : PlayerProfile.ColorIndex;
            for (int i = 0; i < _salaMarcos.Length; i++)
                _salaMarcos[i].color = i == elegido ? Color.white : buttonColor;
        }

        // Llegue con la partida empezada: solo queda esperar
        if (sala.EsperandoPermiso || (sala.FaseActual == SalaEspera.Fase.EnJuego))
        {
            _salaTitulo.text = "PARTIDA EN CURSO";
            _salaSubtitulo.text = "Esperando a que el anfitrión te deje entrar...";
            _salaBoton.SetActive(false);
            _salaAviso.text = "Si no responde en unos segundos, la solicitud se rechaza sola";
            return;
        }

        int jugadores = sala.JugadoresEnSala();
        int faltan = sala.FaltanPorEstarListos();
        _salaBoton.SetActive(true);

        if (sala.FaseActual == SalaEspera.Fase.CuentaAtras)
        {
            _salaTitulo.text = "LA PARTIDA EMPIEZA EN  " + Mathf.CeilToInt(sala.SegundosParaEmpezar);
            _salaSubtitulo.text = "";
        }
        else
        {
            _salaTitulo.text = "SALA DE ESPERA";
            _salaSubtitulo.text = jugadores + (jugadores == 1 ? " jugador" : " jugadores") +
                                  (faltan > 0 ? "   ·   faltan " + faltan + " por estar listos" : "   ·   todos listos");
        }

        string tecla = Controles.NombreTecla(Controles.Tecla(Accion.Chat));
        if (sala.IsServer)
        {
            bool puede = faltan == 0 && sala.FaseActual == SalaEspera.Fase.Sala;
            _salaBotonTexto.text = sala.FaseActual == SalaEspera.Fase.CuentaAtras ? "EMPEZANDO..." : "EMPEZAR PARTIDA";
            // Sin poder empezar, el boton se ve apagado (lo pinta BotonMenu)
            _salaBotonComp.interactable = puede;
            _salaBotonEstilo.QuitarColorBase();
            _salaAviso.text = faltan > 0
                ? "Eres el anfitrión: podrás empezar cuando todos estén listos.   " + tecla + ": chat"
                : "Eres el anfitrión: empieza cuando quieras.   " + tecla + ": chat";
        }
        else
        {
            bool listo = sala.LocalListo;
            _salaBotonTexto.text = listo ? "LISTO  (pulsa para cancelar)" : "ESTOY LISTO";
            _salaBotonComp.interactable = true;
            if (listo) _salaBotonEstilo.FijarColorBase(new Color(0.2f, 0.42f, 0.27f, 1f));
            else _salaBotonEstilo.QuitarColorBase();
            _salaAviso.text = (listo ? "Esperando a que el anfitrión empiece la partida." : "Marca LISTO cuando lo estés.") +
                              "   " + tecla + ": chat";
        }
    }

    // ---------- PAUSA (Escape dentro de la partida) ----------

    private void BuildPauseTab()
    {
        float w = _content.sizeDelta.x;
        float y = _content.sizeDelta.y / 2f + 6f;
        var session = onlineSession;

        // El rotulo "PAUSA" lo pone la cabecera del panel
        y -= 34f;
        _pauseInfo = Label("info", "", _content, new Vector2(0f, y), new Vector2(w, 22f),
            14, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.75f));

        if (session != null && !string.IsNullOrEmpty(session.JoinCode))
        {
            y -= 38f;
            Label("codigo", "CÓDIGO:  " + session.JoinCode, _content, new Vector2(-70f, y),
                new Vector2(w - 160f, 28f), 20, TextAnchor.MiddleLeft, Color.white);
            Button("Copiar", _content, new Vector2(w / 2f - 70f, y), new Vector2(130f, 28f),
                () => Portapapeles.Copiar(session.JoinCode));
        }

        // Solo el anfitrion decide si puede entrar gente con la partida empezada
        _pauseLock = null;
        _pauseLockButton = null;
        if (session != null && session.IsHost)
        {
            y -= 38f;
            _pauseLock = Label("cerrada", "", _content, new Vector2(-70f, y),
                new Vector2(w - 160f, 24f), 14, TextAnchor.MiddleLeft, Color.white);
            Button boton = Button("Cerrar partida", _content, new Vector2(w / 2f - 70f, y),
                new Vector2(130f, 28f), () => session.SetGameLocked(!session.IsGameLocked));
            _pauseLockButton = boton.GetComponentInChildren<Text>();
        }

        float abajo = -_content.sizeDelta.y / 2f;
        Button("SEGUIR JUGANDO", _content, new Vector2(0f, abajo + 122f), new Vector2(280f, 40f),
            NetworkUI.CloseMenu, accentColor);
        Button("OPCIONES", _content, new Vector2(0f, abajo + 74f), new Vector2(280f, 40f),
            OpenOptionsOverlay);
        Button("SALIR DE LA PARTIDA", _content, new Vector2(0f, abajo + 26f), new Vector2(280f, 40f),
            NetworkUI.LeaveGame, new Color(0.35f, 0.1f, 0.1f, 1f));

        UpdatePauseTexts();
    }

    // Lo que puede cambiar con la pausa abierta: jugadores conectados y el candado
    private void UpdatePauseTexts()
    {
        var nm = NetworkManager.Singleton;
        if (nm == null) return;

        if (_pauseInfo != null)
        {
            string rol = nm.IsHost ? "Anfitrión" : (nm.IsServer ? "Servidor" : "Invitado");
            _pauseInfo.text = nm.IsServer
                ? rol + "   ·   jugadores conectados: " + nm.ConnectedClientsIds.Count
                : rol;
        }

        if (_pauseLock != null && onlineSession != null)
        {
            bool cerrada = onlineSession.IsGameLocked;
            _pauseLock.text = cerrada ? "Partida cerrada: no puede entrar nadie más"
                                      : "Partida abierta: se puede entrar con la partida empezada";
            if (_pauseLockButton != null) _pauseLockButton.text = cerrada ? "Abrir partida" : "Cerrar partida";
        }
    }

    // ---------- Pestana CREAR ----------

    // Rotulo de un campo: pequeno, en mayusculas y apagado, encima del campo
    private Text Rotulo(string texto, Vector2 pos, float ancho, TextAnchor alineacion = TextAnchor.MiddleLeft)
    {
        // Con la letra de texto: Oswald tan pequena se apelmazaba y no se leian los espacios
        Text t = Label("Rotulo", texto.ToUpperInvariant(), _content, pos, new Vector2(ancho, 20f), 12,
            alineacion, EstiloMenu.TextoSuave);
        t.font = EstiloMenu.TextoFuente;
        return t;
    }

    private Text _ayudaVisibilidad;

    private void BuildCreateTab()
    {
        float w = _content.sizeDelta.x;
        float y = _content.sizeDelta.y / 2f - 12f;

        Rotulo("Nombre de la partida", new Vector2(0f, y), w);
        _nameInput = Input("nombre", "Partida de " + PlayerProfile.Name, _content,
            new Vector2(0f, y - 32f), new Vector2(w, 40f), false);

        // Dos columnas: jugadores (izquierda) y visibilidad (derecha)
        y -= 92f;
        float izq = -w / 4f - 5f, der = w / 4f + 5f, col = w / 2f - 10f;

        Rotulo("Jugadores", new Vector2(izq, y), col);
        float x0 = -w / 2f;
        Text jugadores = Label("num", _maxPlayers.ToString(), _content, new Vector2(x0 + 80f, y - 34f),
            new Vector2(60f, 36f), 22, TextAnchor.MiddleCenter, EstiloMenu.Texto);
        jugadores.font = EstiloMenu.Titulos;
        Button("-", _content, new Vector2(x0 + 20f, y - 34f), new Vector2(40f, 36f), () =>
        {
            _maxPlayers = Mathf.Max(2, _maxPlayers - 1);
            jugadores.text = _maxPlayers.ToString();
        });
        Button("+", _content, new Vector2(x0 + 140f, y - 34f), new Vector2(40f, 36f), () =>
        {
            _maxPlayers = Mathf.Min(8, _maxPlayers + 1);
            jugadores.text = _maxPlayers.ToString();
        });

        Rotulo("Visibilidad", new Vector2(der, y), col);
        Button publica = null, privada = null;
        publica = Button("PÚBLICA", _content, new Vector2(10f + 68f, y - 34f), new Vector2(136f, 36f), () =>
        {
            _isPrivate = false;
            MarcarVisibilidad(publica, privada);
        });
        privada = Button("PRIVADA", _content, new Vector2(10f + 68f + 140f, y - 34f), new Vector2(136f, 36f), () =>
        {
            _isPrivate = true;
            MarcarVisibilidad(publica, privada);
        });

        y -= 92f;
        Rotulo("Contraseña (opcional)", new Vector2(0f, y), w);
        _passwordInput = Input("pass", "", _content, new Vector2(0f, y - 32f), new Vector2(w, 40f), true);

        // Abajo: que significa la visibilidad elegida, y el boton principal
        float abajo = -_content.sizeDelta.y / 2f;
        _ayudaVisibilidad = Label("ayuda", "", _content, new Vector2(-w / 2f + 155f, abajo + 26f),
            new Vector2(310f, 40f), 13, TextAnchor.MiddleLeft, EstiloMenu.TextoTenue);
        MarcarVisibilidad(publica, privada);

        Button("CREAR PARTIDA", _content, new Vector2(w / 2f - 120f, abajo + 26f),
            new Vector2(240f, 46f), () =>
            {
                PostUI(uiStart);
                EmpezarEntrada();
                onlineSession.CreateOnlineGame(new OnlineSession.GameConfig
                {
                    name = _nameInput.text,
                    maxPlayers = _maxPlayers,
                    isPrivate = _isPrivate,
                    password = _passwordInput.text
                });
            }, accentColor, false);
    }

    private void MarcarVisibilidad(Button publica, Button privada)
    {
        if (publica != null) publica.GetComponent<BotonMenu>().Marcado = !_isPrivate;
        if (privada != null) privada.GetComponent<BotonMenu>().Marcado = _isPrivate;
        if (_ayudaVisibilidad != null)
            _ayudaVisibilidad.text = _isPrivate ? "Privada: solo se entra con el código."
                                                : "Pública: aparece en Buscar partida.";
    }

    // ---------- Pestana BUSCAR ----------

    private void BuildBrowseTab()
    {
        float w = _content.sizeDelta.x;
        float top = _content.sizeDelta.y / 2f;
        var sessions = onlineSession != null ? onlineSession.AvailableSessions : null;
        int total = sessions != null ? sessions.Count : 0;

        Label("cuantas", total == 0 ? "Ninguna partida abierta" : total == 1 ? "1 partida abierta" : total + " partidas abiertas",
            _content, new Vector2(-w / 2f + 150f, top - 18f), new Vector2(300f, 28f), 15,
            TextAnchor.MiddleLeft, EstiloMenu.TextoSuave);
        Button("ACTUALIZAR", _content, new Vector2(w / 2f - 70f, top - 18f), new Vector2(140f, 32f),
            () => { onlineSession.RefreshSessionList(); Invoke(nameof(RefreshBrowse), 1.5f); });

        if (total == 0)
        {
            Label("vacio", "No hay partidas abiertas ahora mismo.", _content, new Vector2(0f, 24f),
                new Vector2(w, 26f), 16, TextAnchor.MiddleCenter, EstiloMenu.Texto);
            Label("vacio2", "Crea una, o pide el código a quien la haya creado.", _content, new Vector2(0f, -6f),
                new Vector2(w, 22f), 13, TextAnchor.MiddleCenter, EstiloMenu.TextoTenue);
        }
        else
        {
            float y = top - 64f;
            int shown = Mathf.Min(total, 5);

            for (int i = 0; i < shown; i++)
            {
                ISessionInfo info = sessions[i];
                string id = info.Id;
                bool joinable = !info.IsLocked && info.AvailableSlots > 0;
                bool needsPassword = info.HasPassword;

                Button fila = Button("", _content, new Vector2(0f, y), new Vector2(w, 42f), () =>
                {
                    _selectedSessionId = id;
                    string typed = _joinPasswordInput != null ? _joinPasswordInput.text : "";

                    // Intentar entrar sin la contrasena deja la red en mal estado y
                    // luego ya no se puede entrar en ninguna partida. Mejor no intentarlo.
                    if (needsPassword && string.IsNullOrWhiteSpace(typed))
                    {
                        _status.text = "Esa partida pide contraseña: escríbela abajo y vuelve a pulsar";
                        PlayClick();
                        return;
                    }

                    PostUI(uiStart);
                    EmpezarEntrada();
                    onlineSession.JoinSessionById(id, typed);
                }, null, false);
                fila.interactable = joinable;

                Label("nombre", info.Name, fila.transform, new Vector2(-w / 2f + 16f + (w - 220f) / 2f, 0f),
                    new Vector2(w - 220f, 42f), 16, TextAnchor.MiddleLeft, joinable ? EstiloMenu.Texto : EstiloMenu.TextoTenue);

                string estado = (info.MaxPlayers - info.AvailableSlots) + "/" + info.MaxPlayers;
                if (info.HasPassword) estado = "con contraseña   ·   " + estado;
                if (info.IsLocked) estado = "cerrada   ·   " + estado;
                Label("estado", estado, fila.transform, new Vector2(w / 2f - 16f - 100f, 0f),
                    new Vector2(200f, 42f), 14, TextAnchor.MiddleRight, EstiloMenu.TextoSuave);

                y -= 48f;
            }
        }

        Rotulo("Contraseña (si la pide)", new Vector2(0f, -top + 62f), w);
        _joinPasswordInput = Input("joinpass", "", _content, new Vector2(0f, -top + 30f), new Vector2(w, 38f), true);
    }

    private void RefreshBrowse()
    {
        if (_tab == Tab.Buscar) ShowTab(Tab.Buscar);
    }

    // ---------- Pestana CODIGO ----------

    private void BuildCodeTab()
    {
        float w = _content.sizeDelta.x;

        Rotulo("Código de la partida", new Vector2(0f, 82f), 320f, TextAnchor.MiddleCenter);

        // Campo grande, centrado y en mayusculas: el codigo se lee y se dicta mejor asi
        _codeInput = Input("codigo", "", _content, new Vector2(0f, 38f), new Vector2(320f, 58f), false);
        _codeInput.textComponent.font = EstiloMenu.Titulos;
        _codeInput.textComponent.fontSize = 30;
        _codeInput.textComponent.alignment = TextAnchor.MiddleCenter;
        _codeInput.characterLimit = 12;
        _codeInput.onValidateInput += (texto, indice, c) => char.IsLetterOrDigit(c) ? char.ToUpperInvariant(c) : '\0';

        Button("UNIRSE", _content, new Vector2(0f, -32f), new Vector2(320f, 46f),
            () => { PostUI(uiStart); EmpezarEntrada(); onlineSession.JoinOnlineGame(_codeInput.text); },
            accentColor, false);

        Label("l6", "Para partidas privadas: pide el código a quien la creó.", _content,
            new Vector2(0f, -84f), new Vector2(w, 22f), 13, TextAnchor.MiddleCenter, EstiloMenu.TextoTenue);
    }

    // ---------- Pestana CUENTA ----------
    // Usuario y contrasena en los servicios de Unity (ver Cuenta.cs). Es la base
    // de las licencias: lo comprado se apuntara en la cuenta.

    private void BuildAccountTab()
    {
        float w = _content.sizeDelta.x;
        float top = _content.sizeDelta.y / 2f;
        string perfil = onlineSession != null ? onlineSession.ResolveProfileName() : "";

        // La primera vez, recuperar la sesion guardada en este dispositivo (si la hay)
        if (!_cuentaPreparada)
        {
            _cuentaPreparada = true;
            RecuperarSesion(perfil);
        }

        if (Cuenta.Conectada)
        {
            BuildAccountConnected(w);
            return;
        }

        Label("c_titulo", Cuenta.Obligatoria ? "Inicia sesión para jugar online."
                                              : "Inicia sesión (en pruebas también se puede jugar sin cuenta).",
            _content, new Vector2(0f, top - 16f), new Vector2(w, 24f), 15, TextAnchor.MiddleLeft, EstiloMenu.TextoSuave);

        Rotulo("Usuario", new Vector2(0f, top - 56f), w);
        _usuarioInput = Input("usuario", "", _content, new Vector2(0f, top - 88f), new Vector2(w, 40f), false);
        _usuarioInput.characterLimit = 20;

        Rotulo("Contraseña", new Vector2(0f, top - 128f), w);
        _contrasenaInput = Input("contrasena", "", _content, new Vector2(0f, top - 160f), new Vector2(w, 40f), true);
        _contrasenaInput.characterLimit = 30;

        Button("ENTRAR", _content, new Vector2(-w / 2f + 90f, top - 222f), new Vector2(180f, 44f),
            () => UsarCuenta(perfil, false), accentColor);
        Button("CREAR CUENTA", _content, new Vector2(-w / 2f + 90f + 196f, top - 222f), new Vector2(180f, 44f),
            () => UsarCuenta(perfil, true));

        _cuentaEstado = Label("c_estado", "", _content, new Vector2(0f, top - 270f), new Vector2(w, 36f),
            14, TextAnchor.MiddleLeft, EstiloMenu.Aviso);
        Label("c_reglas", "La contraseña debe tener de 8 a 30 caracteres, con mayúscula, minúscula, número y símbolo.",
            _content, new Vector2(0f, -top + 14f), new Vector2(w, 22f), 12, TextAnchor.MiddleLeft, EstiloMenu.TextoTenue);
    }

    private static bool _cuentaPreparada;
    private InputField _codigoLicencia;
    private Text _licenciaMensaje;
    private List<string> _codigosCreados = new List<string>();

    // Con sesion iniciada: quien eres, si tienes el juego, canjear codigos y (admins) crearlos
    private void BuildAccountConnected(float w)
    {
        float top = _content.sizeDelta.y / 2f;

        Rotulo("Sesión iniciada como", new Vector2(0f, top - 14f), w);
        Text usuario = Label("c_usuario", Cuenta.Usuario, _content, new Vector2(0f, top - 46f), new Vector2(w, 40f),
            30, TextAnchor.MiddleLeft, EstiloMenu.Texto);
        usuario.font = EstiloMenu.Titulos;

        float y = top - 96f;
        if (!Licencia.Comprobada && _errorLicencia != null)
        {
            // Fallo al preguntar (sin internet, servidor caido): se reintenta a mano.
            // Antes se volvia a preguntar sin parar mientras la pestana estaba abierta.
            Label("c_lic", _errorLicencia, _content, new Vector2(0f, y), new Vector2(w, 24f),
                13, TextAnchor.MiddleLeft, EstiloMenu.Error);
            Button("REINTENTAR", _content, new Vector2(-w / 2f + 80f, y - 42f), new Vector2(160f, 36f), () =>
            {
                _errorLicencia = null;
                ShowTab(Tab.Cuenta);
            }, accentColor);
        }
        else if (!Licencia.Comprobada)
        {
            Label("c_lic", "Comprobando la licencia…", _content, new Vector2(0f, y), new Vector2(w, 24f),
                15, TextAnchor.MiddleLeft, EstiloMenu.TextoSuave);
            if (!_comprobandoLicencia) ComprobarLicenciaYMostrar();
        }
        else if (Licencia.Tiene)
        {
            Label("c_lic", "•  Tienes Posuying: vale en PC, móvil y navegador.", _content, new Vector2(0f, y),
                new Vector2(w, 24f), 15, TextAnchor.MiddleLeft, EstiloMenu.Ok);
        }
        else
        {
            Label("c_lic", "•  Esta cuenta aún no tiene Posuying.", _content, new Vector2(0f, y),
                new Vector2(w, 24f), 15, TextAnchor.MiddleLeft, EstiloMenu.Aviso);
            Rotulo("Canjear un código", new Vector2(0f, y - 38f), w);
            _codigoLicencia = Input("codigoLicencia", "", _content, new Vector2(-75f, y - 70f), new Vector2(w - 150f, 40f), false);
            _codigoLicencia.characterLimit = 0;   // sin limite: al pegar varios codigos se coge el primero
            Button("CANJEAR", _content, new Vector2(w / 2f - 66f, y - 70f), new Vector2(132f, 40f), CanjearCodigo, accentColor);
        }

        float yAdmin = -top + 96f;
        if (Licencia.EsAdmin && _codigosCreados.Count > 0)
        {
            Button("CREAR 5 CÓDIGOS", _content, new Vector2(-w / 2f + 105f, yAdmin), new Vector2(210f, 34f), CrearCodigosAdmin);
            Button("COPIAR CÓDIGOS", _content, new Vector2(-w / 2f + 105f + 222f, yAdmin), new Vector2(210f, 34f), () =>
            {
                Portapapeles.Copiar(string.Join("\n", _codigosCreados));
                if (_licenciaMensaje != null) _licenciaMensaje.text = string.Join("   ", _codigosCreados) + "\n(copiados)";
            }, accentColor);
        }
        else if (Licencia.EsAdmin)
            Button("CREAR 5 CÓDIGOS", _content, new Vector2(-w / 2f + 105f, yAdmin), new Vector2(210f, 34f), CrearCodigosAdmin);

        _licenciaMensaje = Label("c_msg", "", _content, new Vector2(0f, yAdmin - 40f), new Vector2(w, 40f),
            13, TextAnchor.MiddleLeft, EstiloMenu.Aviso);

        Button("CERRAR SESIÓN", _content, new Vector2(w / 2f - 100f, -top + 20f), new Vector2(200f, 36f),
            () => { Cuenta.Salir(); Licencia.Olvidar(); _codigosCreados.Clear(); _errorLicencia = null; ShowTab(Tab.Cuenta); }, new Color(0.35f, 0.1f, 0.1f, 1f));
    }

    private bool _comprobandoLicencia;
    private string _errorLicencia;

    private async void ComprobarLicenciaYMostrar()
    {
        _comprobandoLicencia = true;
        string error = await Licencia.Comprobar();
        _comprobandoLicencia = false;
        _errorLicencia = error;
        if (this == null || _tab != Tab.Cuenta) return;
        ShowTab(Tab.Cuenta);
    }

    private async void CanjearCodigo()
    {
        if (_cuentaOcupada || _codigoLicencia == null) return;
        _cuentaOcupada = true;
        if (_licenciaMensaje != null) _licenciaMensaje.text = "Canjeando...";
        var (ok, mensaje) = await Licencia.Canjear(_codigoLicencia.text);
        _cuentaOcupada = false;
        if (this == null || _tab != Tab.Cuenta) return;
        if (ok) { PostUI(uiStart); ShowTab(Tab.Cuenta); }
        if (_licenciaMensaje != null) _licenciaMensaje.text = mensaje;
    }

    private async void CrearCodigosAdmin()
    {
        if (_cuentaOcupada) return;
        _cuentaOcupada = true;
        if (_licenciaMensaje != null) _licenciaMensaje.text = "Creando códigos...";
        var (codigos, mensaje) = await Licencia.CrearCodigos(5, "Creados desde el juego");
        _cuentaOcupada = false;
        // Se guardan antes de mirar la pantalla: si se cambio de pestana mientras tanto,
        // siguen ahi al volver (antes se perdian aunque ya existian en el servidor)
        if (codigos.Count > 0) _codigosCreados = codigos;
        if (this == null || _licenciaMensaje == null) return;
        if (codigos.Count > 0)
        {
            // En el navegador solo se puede copiar justo al pulsar: por eso el boton COPIAR
            if (_tab == Tab.Cuenta) ShowTab(Tab.Cuenta);
            Portapapeles.Copiar(string.Join("\n", codigos));
            if (_licenciaMensaje != null)
                _licenciaMensaje.text = string.Join("   ", codigos) + "\n(si no se han copiado, pulsa COPIAR CÓDIGOS)";
        }
        else _licenciaMensaje.text = mensaje;
    }

    private async void RecuperarSesion(string perfil)
    {
        try { await Cuenta.Preparar(perfil); }
        catch (System.Exception e) { Debug.LogWarning("[Cuenta] " + e.Message); return; }
        if (this != null && _tab == Tab.Cuenta && Cuenta.Conectada) ShowTab(Tab.Cuenta);
    }

    private async void UsarCuenta(string perfil, bool crear)
    {
        if (_cuentaOcupada || _usuarioInput == null) return;
        _cuentaOcupada = true;
        if (_cuentaEstado != null) _cuentaEstado.text = crear ? "Creando la cuenta..." : "Entrando...";

        string error = crear
            ? await Cuenta.Crear(perfil, _usuarioInput.text, _contrasenaInput.text)
            : await Cuenta.Entrar(perfil, _usuarioInput.text, _contrasenaInput.text);
        _cuentaOcupada = false;

        if (this == null) return;   // se cerro el menu mientras tanto
        if (error == null) { Licencia.Olvidar(); _errorLicencia = null; _codigosCreados.Clear(); PostUI(uiStart); ShowTab(Tab.Cuenta); }
        else if (_cuentaEstado != null) _cuentaEstado.text = error;
    }

    // ---------- Pestana OPCIONES ----------

    private void BuildOptionsTab()
    {
        GameSettings.Load();

        if (_resIndex < 0)
        {
            _resIndex = GameSettings.IndexOfCurrentResolution();
            _fullscreen = GameSettings.SavedFullscreen;
        }

        float w = _content.sizeDelta.x;
        float top = _content.sizeDelta.y / 2f;
        _rowStep = _optionsTab == OptionsTab.Graficos ? 27f : 32f;

        // Sub-pestanas de categoria
        string[] names = { "GENERAL", "GRÁFICOS", "AUDIO", "CONTROLES" };
        float tabW = 122f;

        for (int i = 0; i < names.Length; i++)
        {
            OptionsTab tab = (OptionsTab)i;
            float x = (i - (names.Length - 1) * 0.5f) * tabW * 1.05f;
            Button sub = Button(names[i], _content, new Vector2(x, top - 16f), new Vector2(tabW, 30f),
                () => { _optionsTab = tab; ShowTab(Tab.Opciones); });
            sub.GetComponent<BotonMenu>().Marcado = _optionsTab == tab;
        }

        switch (_optionsTab)
        {
            case OptionsTab.General: BuildGeneralOptions(); break;
            case OptionsTab.Graficos: BuildGraphicsOptions(); break;
            case OptionsTab.Audio: BuildAudioOptions(); break;
            case OptionsTab.Controles: BuildControlsOptions(); break;
        }

        // El audio se aplica solo al mover los sliders: en esa pestana APLICAR
        // sobra y solo haria pensar que hay que pulsarlo
        bool needsApply = _optionsTab != OptionsTab.Audio && _optionsTab != OptionsTab.Controles;

        // En partida el boton comparte fila con el de volver
        float applyX = OptionsOverlayOpen ? -110f : 0f;

        if (needsApply)
        {
            Button("APLICAR", _content, new Vector2(applyX, -top + 24f), new Vector2(200f, 34f), () =>
            {
                GameSettings.ApplyResolution(GameSettings.Resolutions[_resIndex], _fullscreen);
                GameSettings.SaveAndApply();
            }, accentColor);
        }

        if (OptionsOverlayOpen)
        {
            Button("VOLVER", _content, new Vector2(needsApply ? 110f : 0f, -top + 24f),
                new Vector2(200f, 34f), CloseOptionsOverlay);
        }
    }

    // ---------- Categorias ----------

    private void BuildGeneralOptions()
    {
        float w = _content.sizeDelta.x;

        // Nombre del jugador
        float y = RowY(0);
        Label("lname", "Tu nombre", _content, new Vector2(-w / 2f + 85f, y),
            new Vector2(170f, 22f), 14, TextAnchor.MiddleLeft, Color.white);

        if (PlayerProfile.NombreDeCuenta)
        {
            // Con cuenta, el nombre es el de la cuenta (ver PlayerProfile)
            Label("vname", PlayerProfile.Name + "  (el de tu cuenta)", _content, new Vector2(w / 2f - 130f, y),
                new Vector2(220f, 28f), 14, TextAnchor.MiddleLeft, Color.white);
        }
        else
        {
            InputField nameField = Input("nombreJugador", PlayerProfile.Name, _content,
                new Vector2(w / 2f - 130f, y), new Vector2(220f, 28f), false);
            nameField.characterLimit = PlayerProfile.MaxLength;
            nameField.onEndEdit.AddListener(value => PlayerProfile.Name = value);
        }

        // Deslizante y en vivo: con los pasos de 0,25 de antes no se podia afinar,
        // y asi se nota al momento si la ajustas con la partida en marcha
        SensitivityRow(1);

        ToggleRow(2, "Invertir eje Y", () => GameSettings.OnOff(GameSettings.InvertY),
            () => GameSettings.InvertY = !GameSettings.InvertY);

        StepRow(3, "Campo de visión", () => Mathf.RoundToInt(GameSettings.FieldOfView) + " grados",
            () => GameSettings.FieldOfView = Mathf.Max(60f, GameSettings.FieldOfView - 5f),
            () => GameSettings.FieldOfView = Mathf.Min(110f, GameSettings.FieldOfView + 5f));

        // Los NPCs los crea el servidor, asi que aqui solo manda el anfitrion.
        // Se puede cambiar en mitad de la partida: aparecen o desaparecen al vuelo.
        ToggleRow(4, "Compañeros NPC", () => GameSettings.OnOff(GameSettings.NpcsEnabled),
            () => GameSettings.NpcsEnabled = !GameSettings.NpcsEnabled);

        StepRow(5, "Cuántos NPC", () => GameSettings.NpcCount.ToString(),
            () => GameSettings.NpcCount = Mathf.Max(1, GameSettings.NpcCount - 1),
            () => GameSettings.NpcCount = Mathf.Min(8, GameSettings.NpcCount + 1));

        // El minimapa es cosa de cada jugador: no depende del anfitrion
        ToggleRow(6, "Minimapa", () => GameSettings.OnOff(GameSettings.MinimapEnabled),
            () => GameSettings.MinimapEnabled = !GameSettings.MinimapEnabled);

        StepRow(7, "Alcance minimapa", () => Mathf.RoundToInt(GameSettings.MinimapRange) + " m",
            () => GameSettings.MinimapRange = Mathf.Max(15f, GameSettings.MinimapRange - 5f),
            () => GameSettings.MinimapRange = Mathf.Min(100f, GameSettings.MinimapRange + 5f));
    }

    private void BuildGraphicsOptions()
    {
        var list = GameSettings.Resolutions;

        // En movil y navegador la pantalla la decide el sistema: esas dos filas sobran
        if (Plataforma.EligeResolucion)
        {
            StepRow(0, "Resolución",
                () => list[Mathf.Clamp(_resIndex, 0, list.Count - 1)].x + " x " +
                      list[Mathf.Clamp(_resIndex, 0, list.Count - 1)].y,
                () => _resIndex = (_resIndex - 1 + list.Count) % list.Count,
                () => _resIndex = (_resIndex + 1) % list.Count);

            ToggleRow(1, "Pantalla", () => _fullscreen ? "Completa" : "En ventana",
                () => _fullscreen = !_fullscreen);
        }
        else
        {
            // La build tambien: para comprobar de un vistazo que todos tienen la misma
            Label("plataforma", "Jugando en " + Plataforma.Nombre + " · versión " + Plataforma.Version +
                                " · build " + Plataforma.Huella,
                _content, new Vector2(0f, RowY(0) - _rowStep * 0.5f), new Vector2(_content.sizeDelta.x, 24f),
                13, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.6f));
        }

        StepRow(2, "Calidad", () => QualitySettings.names[Mathf.Clamp(GameSettings.QualityLevel, 0, QualitySettings.names.Length - 1)],
            () => GameSettings.QualityLevel = Mathf.Max(0, GameSettings.QualityLevel - 1),
            () => GameSettings.QualityLevel = Mathf.Min(QualitySettings.names.Length - 1, GameSettings.QualityLevel + 1));

        StepRow(3, "Fotogramas", () => GameSettings.FpsLabel(GameSettings.TargetFps),
            () => GameSettings.TargetFps = StepFps(-1),
            () => GameSettings.TargetFps = StepFps(1));

        StepRow(4, "Distancia sombras", () => Mathf.RoundToInt(GameSettings.ShadowDistance) + " m",
            () => GameSettings.ShadowDistance = Mathf.Max(10f, GameSettings.ShadowDistance - 10f),
            () => GameSettings.ShadowDistance = Mathf.Min(100f, GameSettings.ShadowDistance + 10f));

        StepRow(5, "Escala de render", () => GameSettings.Percent(GameSettings.RenderScale),
            () => GameSettings.RenderScale = Mathf.Max(0.5f, GameSettings.RenderScale - 0.1f),
            () => GameSettings.RenderScale = Mathf.Min(1f, GameSettings.RenderScale + 0.1f));

        ToggleRow(6, "Contador de FPS", () => GameSettings.OnOff(GameSettings.ShowFps),
            () => GameSettings.ShowFps = !GameSettings.ShowFps);

        // La bruma se nota al momento, sin pulsar APLICAR (APLICAR la deja guardada)
        if (Plataforma.HayBrumaVolumetrica)
            StepRow(7, "Bruma volumetrica", () => GameSettings.FogQualityNames[Mathf.Clamp(GameSettings.FogQuality, 0, 3)],
                () => GameSettings.FogQuality = Mathf.Max(0, GameSettings.FogQuality - 1),
                () => GameSettings.FogQuality = Mathf.Min(3, GameSettings.FogQuality + 1));
        else
            ToggleRow(7, "Bruma volumetrica", () => "No disponible en " + Plataforma.Nombre, () => { });

        StepRow(8, "Densidad de la bruma", () => GameSettings.FogDensityNames[Mathf.Clamp(GameSettings.FogDensity, 0, 2)],
            () => GameSettings.FogDensity = Mathf.Max(0, GameSettings.FogDensity - 1),
            () => GameSettings.FogDensity = Mathf.Min(2, GameSettings.FogDensity + 1));

        Label("nota_fps", "\"VSync\" sincroniza con tu monitor; para bajar consumo, elige un límite concreto (60, 75...).",
            _content, new Vector2(0f, RowY(9) + 2f), new Vector2(_content.sizeDelta.x, 20f),
            11, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.55f));
    }

    // El audio se aplica al instante mientras arrastras: aqui no hace falta APLICAR
    private void BuildAudioOptions()
    {
        SliderRow(0, "Volumen general", GameSettings.MasterVolume,
            v => { GameSettings.MasterVolume = v; GameSettings.ApplyVolumes(); },
            () => GameSettings.Percent(GameSettings.MasterVolume));

        SliderRow(1, "Música", GameSettings.MusicVolume,
            v => { GameSettings.MusicVolume = v; GameSettings.ApplyVolumes(); },
            () => GameSettings.Percent(GameSettings.MusicVolume));

        SliderRow(2, "Efectos", GameSettings.SfxVolume,
            v => { GameSettings.SfxVolume = v; GameSettings.ApplyVolumes(); },
            () => GameSettings.Percent(GameSettings.SfxVolume));

        // Hasta el 200 %: hay microfonos que llegan muy bajos y hace falta margen
        SliderRow(3, "Voz de otros jugadores", GameSettings.VoiceVolume,
            v => { GameSettings.VoiceVolume = v; GameSettings.ApplyVolumes(); },
            () => GameSettings.Percent(GameSettings.VoiceVolume), 0f, 2f);

        ToggleRow(4, "Chat de voz", () => GameSettings.OnOff(GameSettings.VoiceEnabled),
            () => { GameSettings.VoiceEnabled = !GameSettings.VoiceEnabled; GameSettings.ApplyVolumes(); PlayerPrefs.Save(); });

        MicRow(5);

        Label("aviso", "Los cambios se aplican al momento.\nLos efectos aún no tienen sonidos: su volumen queda guardado.",
            _content, new Vector2(0f, RowY(7)), new Vector2(_content.sizeDelta.x, 40f),
            12, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.55f));
    }

    // Sensibilidad: barra para el ajuste gordo y botones < > para afinar de
    // centesima en centesima (la barra sola no da para tanto: 1 pixel = 0,03).
    private void SensitivityRow(int index)
    {
        float w = _content.sizeDelta.x;
        float y = RowY(index);
        float right = w / 2f - 105f;

        Label("l_sens", "Sensibilidad ratón", _content, new Vector2(-w / 2f + 85f, y),
            new Vector2(170f, 22f), 14, TextAnchor.MiddleLeft, Color.white);

        Text value = Label("v_sens", GameSettings.MouseSensitivity.ToString("0.00"), _content,
            new Vector2(right + 84f, y), new Vector2(46f, 24f), 14, TextAnchor.MiddleRight, Color.white);

        Slider slider = NewSlider("s_sens", _content, new Vector2(right - 40f, y), new Vector2(150f, 24f));
        slider.minValue = GameSettings.MinSensitivity;
        slider.maxValue = GameSettings.MaxSensitivity;
        slider.SetValueWithoutNotify(GameSettings.MouseSensitivity);

        System.Action<float> poner = v =>
        {
            GameSettings.MouseSensitivity = Mathf.Round(v * 100f) / 100f;
            GameSettings.ApplySensitivity();
            value.text = GameSettings.MouseSensitivity.ToString("0.00");
        };

        slider.onValueChanged.AddListener(v => poner(v));

        var trigger = slider.gameObject.AddComponent<UnityEngine.EventSystems.EventTrigger>();
        var alSoltar = new UnityEngine.EventSystems.EventTrigger.Entry
        {
            eventID = UnityEngine.EventSystems.EventTriggerType.PointerUp
        };
        alSoltar.callback.AddListener(_ => PlayerPrefs.Save());
        trigger.triggers.Add(alSoltar);

        Button("<", _content, new Vector2(right - 130f, y), new Vector2(24f, 24f), () =>
        {
            poner(GameSettings.MouseSensitivity - 0.01f);
            slider.SetValueWithoutNotify(GameSettings.MouseSensitivity);
            PlayerPrefs.Save();
        });

        Button(">", _content, new Vector2(right + 50f, y), new Vector2(24f, 24f), () =>
        {
            poner(GameSettings.MouseSensitivity + 0.01f);
            slider.SetValueWithoutNotify(GameSettings.MouseSensitivity);
            PlayerPrefs.Save();
        });
    }

    // Fila para elegir microfono: < nombre >. Mas ancha que StepRow porque los
    // nombres de los dispositivos son largos; si aun asi no cabe, la letra encoge.
    private void MicRow(int index)
    {
        float w = _content.sizeDelta.x;
        float y = RowY(index);

        Label("l_mic", "Micrófono", _content, new Vector2(-w / 2f + 60f, y),
            new Vector2(120f, 22f), 14, TextAnchor.MiddleLeft, Color.white);

        float centro = w / 2f - 185f;
        Text value = Label("v_mic", GameSettings.MicLabel(), _content, new Vector2(centro, y),
            new Vector2(290f, 24f), 14, TextAnchor.MiddleCenter, Color.white);
        value.resizeTextForBestFit = true;
        value.resizeTextMinSize = 9;
        value.resizeTextMaxSize = 14;

        Button("<", _content, new Vector2(centro - 165f, y), new Vector2(30f, 24f),
            () => { GameSettings.StepMic(-1); value.text = GameSettings.MicLabel(); });

        Button(">", _content, new Vector2(centro + 165f, y), new Vector2(30f, 24f),
            () => { GameSettings.StepMic(1); value.text = GameSettings.MicLabel(); });
    }

    // ---------- CONTROLES: teclado y raton, o mando ----------
    // Cada accion tiene una tecla Y un boton de mando. Arriba se elige cual de las
    // dos columnas se esta viendo; como no caben todas, van por paginas. Todo se
    // guarda nada mas elegirlo: aqui tampoco hace falta APLICAR.

    private bool _controlesMando;
    private int _controlesPagina;
    private const int AccionesPorPagina = 6;

    private void BuildControlsOptions()
    {
        float w = _content.sizeDelta.x;

        // Fila 0: que dispositivo se configura
        Button("TECLADO Y RATÓN", _content, new Vector2(-105f, RowY(0)), new Vector2(200f, 26f),
            () => { _controlesMando = false; _controlesPagina = 0; ShowTab(Tab.Opciones); },
            _controlesMando ? buttonColor : accentColor);
        Button(Controles.EsPlayStation ? "MANDO (PlayStation)" : "MANDO", _content, new Vector2(105f, RowY(0)), new Vector2(200f, 26f),
            () => { _controlesMando = true; _controlesPagina = 0; ShowTab(Tab.Opciones); },
            _controlesMando ? accentColor : buttonColor);

        int paginasDeAcciones = Mathf.CeilToInt(Controles.Cuantas / (float)AccionesPorPagina);
        int paginas = paginasDeAcciones + 1;   // la ultima son los ajustes generales
        _controlesPagina = Mathf.Clamp(_controlesPagina, 0, paginas - 1);

        if (_controlesPagina < paginasDeAcciones)
        {
            int primera = _controlesPagina * AccionesPorPagina;
            for (int i = 0; i < AccionesPorPagina && primera + i < Controles.Cuantas; i++)
                ControlRow(1 + i, (Accion)(primera + i));
        }
        else
        {
            if (_controlesMando)
            {
                SliderRow(1, "Sensibilidad del stick", Controles.SensibilidadMando,
                    v => { Controles.SensibilidadMando = Mathf.Round(v * 20f) / 20f; PlayerPrefs.SetFloat("ctl_sens_mando", Controles.SensibilidadMando); },
                    () => Controles.SensibilidadMando.ToString("0.00"),
                    Controles.MinSensibilidadMando, Controles.MaxSensibilidadMando);

                Label("fijos", "Fijos: moverse con el stick izquierdo, mirar con el derecho, pausa con " +
                      Controles.NombreBoton(BotonMando.Start) + ".\n" +
                      (Controles.MandoConectado ? "Mando detectado." : "No hay ningún mando conectado ahora mismo."),
                    _content, new Vector2(0f, RowY(3)), new Vector2(w, 44f), 12, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.6f));
            }
            else
            {
                Label("fijos", "Fijos: moverse con W A S D, mirar con el ratón, huecos del cinturón con 1-4 o la rueda,\npausa con Escape. La sensibilidad del ratón está en la pestaña General.",
                    _content, new Vector2(0f, RowY(2)), new Vector2(w, 44f), 12, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.6f));
            }

            ToggleRow(4, "Consejos al empezar", () => GameSettings.OnOff(GameSettings.ShowTips),
                () => { GameSettings.ShowTips = !GameSettings.ShowTips; GameSettings.SaveKeys(); });

            Button(_controlesMando ? "Restablecer el mando" : "Restablecer el teclado", _content,
                new Vector2(0f, RowY(6)), new Vector2(260f, 28f),
                () => { Controles.Restablecer(_controlesMando); ShowTab(Tab.Opciones); });
        }

        // Fila 7: paginas
        Button("<", _content, new Vector2(-120f, RowY(7)), new Vector2(30f, 24f),
            () => { _controlesPagina = (_controlesPagina - 1 + paginas) % paginas; ShowTab(Tab.Opciones); });
        Label("pagina", "Página " + (_controlesPagina + 1) + " de " + paginas, _content, new Vector2(0f, RowY(7)),
            new Vector2(180f, 24f), 13, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.8f));
        Button(">", _content, new Vector2(120f, RowY(7)), new Vector2(30f, 24f),
            () => { _controlesPagina = (_controlesPagina + 1) % paginas; ShowTab(Tab.Opciones); });
    }

    // ---------- Eleccion de un control ----------

    /// <summary>True mientras se espera la tecla o el boton nuevo: Escape cancela en vez de cerrar el menu.</summary>
    public static bool CapturingKey { get; private set; }

    private Accion _capturando;
    private bool _capturaDeMando;
    private Text _textoCaptura;
    private RectTransform _botonCaptura;   // el boton de la fila que se esta cambiando
    private int _frameCaptura;
    private float _capturaDesde;

    private string TextoControl(Accion a) =>
        _controlesMando ? Controles.NombreBoton(Controles.Boton(a)) : Controles.NombreTecla(Controles.Tecla(a));

    // Fila con el nombre de la accion y un boton que muestra su control; al pulsarlo, espera el nuevo
    private void ControlRow(int index, Accion accion)
    {
        float w = _content.sizeDelta.x;
        float y = RowY(index);

        Label("l_" + accion, Controles.Etiqueta(accion), _content, new Vector2(-w / 2f + 120f, y),
            new Vector2(240f, 22f), 14, TextAnchor.MiddleLeft, Color.white);

        Button button = null;
        button = Button(TextoControl(accion), _content, new Vector2(w / 2f - 110f, y), new Vector2(190f, 26f), () =>
        {
            CancelKeyCapture();
            _botonCaptura = button.GetComponent<RectTransform>();
            _textoCaptura = button.GetComponentInChildren<Text>();
            _textoCaptura.text = _controlesMando ? "Pulsa un botón..." : "Pulsa una tecla...";
            _capturando = accion;
            _capturaDeMando = _controlesMando;
            _frameCaptura = Time.frameCount;
            _capturaDesde = Time.unscaledTime;
            CapturingKey = true;
        });
    }

    private void CancelKeyCapture()
    {
        if (_textoCaptura != null) _textoCaptura.text = TextoControl(_capturando);
        _textoCaptura = null;
        _botonCaptura = null;
        CapturingKey = false;
    }

    // El raton esta encima del boton que se esta cambiando
    private bool SobreBotonCaptura()
    {
        if (_botonCaptura == null) return false;
        Canvas raiz = canvas != null ? canvas.rootCanvas : null;
        Camera camara = raiz != null && raiz.renderMode != RenderMode.ScreenSpaceOverlay ? raiz.worldCamera : null;
        return RectTransformUtility.RectangleContainsScreenPoint(_botonCaptura, UnityEngine.Input.mousePosition, camara);
    }

    private void UpdateKeyCapture()
    {
        if (!CapturingKey) return;

        // Si la fila ya no existe (se cambio de pestana o se cerro el menu), se cancela
        if (_textoCaptura == null || !_textoCaptura.gameObject.activeInHierarchy) { CapturingKey = false; _textoCaptura = null; _botonCaptura = null; return; }
        if (Time.frameCount <= _frameCaptura + 1) return;   // el propio clic que abre la espera no cuenta

        if (UnityEngine.Input.GetKeyDown(KeyCode.Escape) || Time.unscaledTime - _capturaDesde > 8f) { CancelKeyCapture(); return; }

        if (_capturaDeMando)
        {
            if (!Controles.AlgunBotonPulsado(out BotonMando boton)) return;
            if (boton == BotonMando.Start) { CancelKeyCapture(); return; }   // la pausa es fija
            Controles.PonerBoton(_capturando, boton);
        }
        else
        {
            if (!UnityEngine.Input.anyKeyDown) return;

            // Clic izquierdo: solo se asigna si es sobre el propio boton que se esta
            // cambiando. Fuera de el, cancela. Antes, hacer clic en otro sitio para
            // cancelar asignaba el clic izquierdo a la accion y se lo quitaba a
            // Disparar: el jugador se quedaba sin poder disparar.
            if (UnityEngine.Input.GetKeyDown(KeyCode.Mouse0) && !SobreBotonCaptura())
            {
                CancelKeyCapture();
                return;
            }

            // Suprimir deja la accion sin tecla
            if (UnityEngine.Input.GetKeyDown(KeyCode.Delete)) Controles.PonerTecla(_capturando, KeyCode.None);
            else
            {
                KeyCode elegida = KeyCode.None;
                foreach (KeyCode key in System.Enum.GetValues(typeof(KeyCode)))
                {
                    if (key == KeyCode.None || key >= KeyCode.JoystickButton0) continue;   // los mandos van en su columna
                    if (UnityEngine.Input.GetKeyDown(key)) { elegida = key; break; }
                }
                if (elegida == KeyCode.None) return;
                Controles.PonerTecla(_capturando, elegida);
            }
        }

        // Se repinta la pagina entera: al asignar un control, otra accion puede haberlo perdido
        CapturingKey = false;
        _textoCaptura = null;
        _botonCaptura = null;
        ShowTab(Tab.Opciones);
    }

    // ---------- Menus con el mando ----------
    // La navegacion (cruceta o stick, aceptar y volver) la hace el propio sistema
    // de interfaz de Unity; lo unico que hace falta es que haya un boton elegido
    // por el que empezar, y que se vea cual es.

    private RectTransform _marcaMando;
    private GameObject _ultimoElegido;

    private void UpdateMenuConMando()
    {
        var es = UnityEngine.EventSystems.EventSystem.current;
        if (es == null || _root == null) return;

        bool menuVisible = _root.gameObject.activeInHierarchy;
        GameObject elegido = es.currentSelectedGameObject;

        if (!menuVisible || !Controles.UsandoMando || CapturingKey)
        {
            // Con raton no hace falta marca; y con el menu cerrado no puede quedar nada elegido
            if (!menuVisible && elegido != null) es.SetSelectedGameObject(null);
            if (_marcaMando != null && _marcaMando.gameObject.activeSelf) _marcaMando.gameObject.SetActive(false);
            return;
        }

        if (elegido == null || !elegido.activeInHierarchy || !elegido.transform.IsChildOf(_root))
        {
            // Se vuelve al ultimo si sigue ahi; si no, al primer boton visible
            if (_ultimoElegido != null && _ultimoElegido.activeInHierarchy) elegido = _ultimoElegido;
            else
            {
                elegido = null;
                foreach (var b in _root.GetComponentsInChildren<Button>(false))
                    if (b.IsInteractable()) { elegido = b.gameObject; break; }
            }
            es.SetSelectedGameObject(elegido);
        }
        _ultimoElegido = elegido;
        if (elegido == null) return;

        // Subrayado amarillo bajo el boton elegido
        if (_marcaMando == null)
        {
            _marcaMando = NewRect("MarcaMando", _root, Vector2.zero);
            AddImage(_marcaMando, EstiloMenu.AcentoVivo).raycastTarget = false;
        }
        var rt = elegido.GetComponent<RectTransform>();
        if (rt == null) return;
        _marcaMando.gameObject.SetActive(true);
        _marcaMando.SetParent(rt, false);
        _marcaMando.anchorMin = new Vector2(0f, 0f);
        _marcaMando.anchorMax = new Vector2(1f, 0f);
        _marcaMando.pivot = new Vector2(0.5f, 1f);
        _marcaMando.anchoredPosition = Vector2.zero;
        _marcaMando.sizeDelta = new Vector2(0f, 2f);
    }

    // ---------- Filas reutilizables ----------

    // Graficos tiene mas filas que las demas pestanas: van algo mas juntas para que quepan
    private float _rowStep = 32f;
    private float RowY(int index) => _content.sizeDelta.y / 2f - 58f - index * _rowStep;

    // Fila con < valor >
    private void StepRow(int index, string label, System.Func<string> read,
        System.Action previous, System.Action next)
    {
        float w = _content.sizeDelta.x;
        float y = RowY(index);
        float right = w / 2f - 105f;

        Label("l_" + label, label, _content, new Vector2(-w / 2f + 85f, y),
            new Vector2(170f, 22f), 14, TextAnchor.MiddleLeft, Color.white);

        Text value = Label("v_" + label, read(), _content, new Vector2(right, y),
            new Vector2(120f, 24f), 14, TextAnchor.MiddleCenter, Color.white);

        Button("<", _content, new Vector2(right - 82f, y), new Vector2(30f, 24f),
            () => { previous(); value.text = read(); });

        Button(">", _content, new Vector2(right + 82f, y), new Vector2(30f, 24f),
            () => { next(); value.text = read(); });
    }

    // Fila con barra deslizante y el valor a la derecha. Cada movimiento llama a
    // onChange, asi que lo que haga onChange se nota mientras arrastras.
    private void SliderRow(int index, string label, float initial,
        System.Action<float> onChange, System.Func<string> read, float min = 0f, float max = 1f)
    {
        float w = _content.sizeDelta.x;
        float y = RowY(index);
        float right = w / 2f - 105f;

        Label("l_" + label, label, _content, new Vector2(-w / 2f + 85f, y),
            new Vector2(170f, 22f), 14, TextAnchor.MiddleLeft, Color.white);

        Text value = Label("v_" + label, read(), _content, new Vector2(right + 80f, y),
            new Vector2(54f, 24f), 14, TextAnchor.MiddleRight, Color.white);

        Slider slider = NewSlider("s_" + label, _content, new Vector2(right - 24f, y),
            new Vector2(170f, 24f));

        // Sin notificar: poner el valor inicial no debe contar como un cambio
        slider.minValue = min;
        slider.maxValue = max;
        slider.SetValueWithoutNotify(Mathf.Clamp(initial, min, max));
        slider.onValueChanged.AddListener(v => { onChange(v); value.text = read(); });

        // Mientras arrastras solo se guarda en memoria; a disco, al soltar
        var trigger = slider.gameObject.AddComponent<UnityEngine.EventSystems.EventTrigger>();
        var alSoltar = new UnityEngine.EventSystems.EventTrigger.Entry
        {
            eventID = UnityEngine.EventSystems.EventTriggerType.PointerUp
        };
        alSoltar.callback.AddListener(_ => PlayerPrefs.Save());
        trigger.triggers.Add(alSoltar);
    }

    // Fila con boton de Cambiar
    private void ToggleRow(int index, string label, System.Func<string> read, System.Action toggle)
    {
        float w = _content.sizeDelta.x;
        float y = RowY(index);
        float right = w / 2f - 105f;

        Label("l_" + label, label, _content, new Vector2(-w / 2f + 85f, y),
            new Vector2(170f, 22f), 14, TextAnchor.MiddleLeft, Color.white);

        Text value = Label("v_" + label, read(), _content, new Vector2(right - 40f, y),
            new Vector2(140f, 24f), 14, TextAnchor.MiddleCenter, Color.white);

        Button("Cambiar", _content, new Vector2(right + 82f, y), new Vector2(84f, 24f),
            () => { toggle(); value.text = read(); });
    }

    private int StepFps(int direction)
    {
        int index = System.Array.IndexOf(GameSettings.FpsOptions, GameSettings.TargetFps);
        if (index < 0) index = 1;

        index = (index + direction + GameSettings.FpsOptions.Length) % GameSettings.FpsOptions.Length;
        return GameSettings.FpsOptions[index];
    }

    // ---------- Constructores de interfaz ----------

    private RectTransform NewRect(string name, Transform parent, Vector2 size)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;
        return rt;
    }

    private Image AddImage(RectTransform rt, Color color)
    {
        Image image = rt.gameObject.AddComponent<Image>();
        image.color = color;
        return image;
    }

    private Text Label(string name, string content, Transform parent, Vector2 pos, Vector2 size,
        int fontSize, TextAnchor anchor, Color color)
    {
        RectTransform rt = NewRect(name, parent, size);
        rt.anchoredPosition = pos;

        Text text = rt.gameObject.AddComponent<Text>();
        // Rotulos en mayusculas con la tipografia de titulos; el resto, la de texto
        text.font = EsMayusculas(content) ? EstiloMenu.Titulos : _font;
        text.fontSize = fontSize;
        text.alignment = anchor;
        // El blanco puro de antes, al blanco roto de la paleta (respetando la transparencia)
        text.color = color.r > 0.99f && color.g > 0.99f && color.b > 0.99f
            ? new Color(EstiloMenu.Texto.r, EstiloMenu.Texto.g, EstiloMenu.Texto.b, color.a)
            : color;
        text.raycastTarget = false;
        // Oswald es mas alta que la de antes: sin esto, un rotulo justo de alto no se pintaba
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.text = content;
        return text;
    }

    private static bool EsMayusculas(string s)
    {
        if (string.IsNullOrEmpty(s)) return false;
        bool letras = false;
        foreach (char c in s)
        {
            if (char.IsLower(c)) return false;
            if (char.IsLetter(c)) letras = true;
        }
        return letras;
    }

    private static bool Parecido(Color a, Color b) =>
        Mathf.Abs(a.r - b.r) < 0.02f && Mathf.Abs(a.g - b.g) < 0.02f && Mathf.Abs(a.b - b.b) < 0.02f && Mathf.Abs(a.a - b.a) < 0.02f;

    private Button Button(string caption, Transform parent, Vector2 pos, Vector2 size,
        UnityEngine.Events.UnityAction onClick, Color? color = null, bool playClick = true)
    {
        RectTransform rt = NewRect("Btn_" + caption, parent, size);
        rt.anchoredPosition = pos;

        // El color que pide cada sitio decide el estilo: el de acento es el boton
        // principal; el rojo oscuro, salir/abandonar; otro color opaco es un dato
        // (las muestras del uniforme); el resto, un boton normal
        Color c = color ?? buttonColor;
        bool primario = color.HasValue && Parecido(c, accentColor);
        bool peligro = !primario && color.HasValue && c.a > 0.9f && c.r > 0.2f && c.r < 0.5f && c.r > c.g * 2.5f;
        bool deColor = !primario && !peligro && color.HasValue && c.a > 0.9f && !Parecido(c, buttonColor);

        Image bg = AddImage(rt, primario ? EstiloMenu.Acento : deColor ? c : EstiloMenu.BotonFondo);
        Button button = rt.gameObject.AddComponent<Button>();
        button.targetGraphic = bg;
        button.transition = Selectable.Transition.None;   // lo anima BotonMenu, con suavidad
        button.onClick.AddListener(onClick);

        // Sonidos del boton. Los de empezar partida ponen playClick = false
        // porque ya lanzan su propio sonido (uiStart).
        if (playClick)
            button.onClick.AddListener(PlayClick);
        rt.gameObject.AddComponent<UIHoverSound>().onEnter = PlayHover;

        Text label = null;
        if (!string.IsNullOrEmpty(caption))
        {
            bool rotulo = EsMayusculas(caption);
            label = Label("Texto", caption, rt, Vector2.zero, size - new Vector2(14f, 0f), rotulo ? 17 : 15,
                TextAnchor.MiddleCenter, EstiloMenu.Texto);
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 9;
            label.resizeTextMaxSize = rotulo ? 17 : 15;
            label.verticalOverflow = VerticalWrapMode.Truncate;   // para que el ajuste automatico mida el alto
        }

        // Linea de acento abajo, que crece al pasar por encima
        RectTransform linea = null;
        if (!primario && !deColor)
        {
            linea = NewRect("Linea", rt, Vector2.zero);
            linea.anchorMin = new Vector2(0f, 0f);
            linea.anchorMax = new Vector2(1f, 0f);
            linea.pivot = new Vector2(0.5f, 0f);
            linea.sizeDelta = new Vector2(0f, 2f);
            linea.anchoredPosition = Vector2.zero;
            AddImage(linea, peligro ? EstiloMenu.Acento : EstiloMenu.AcentoVivo).raycastTarget = false;
            linea.localScale = new Vector3(0f, 1f, 1f);
        }

        var bm = rt.gameObject.AddComponent<BotonMenu>();
        bm.estilo = primario ? BotonMenu.Estilo.Primario : peligro ? BotonMenu.Estilo.Peligro : BotonMenu.Estilo.Normal;
        bm.texto = label;
        bm.fondo = bg;
        bm.linea = linea;
        if (deColor) bm.FijarColorBase(c);

        return button;
    }

    // Slider de 0 a 1 con el estilo del menu: carril tenue, relleno del color de
    // acento y tirador blanco. Montado a mano porque todo el menu se crea en runtime.
    private Slider NewSlider(string name, Transform parent, Vector2 pos, Vector2 size)
    {
        const float handleWidth = 12f;
        const float trackHeight = 6f;

        RectTransform rt = NewRect(name, parent, size);
        rt.anchoredPosition = pos;

        // Zona de clic invisible con la altura de la fila entera: el carril solo
        // mide 6 px y seria muy dificil de acertar
        AddImage(rt, new Color(0f, 0f, 0f, 0f));

        RectTransform track = NewRect("Carril", rt, Vector2.zero);
        track.anchorMin = new Vector2(0f, 0.5f);
        track.anchorMax = new Vector2(1f, 0.5f);
        track.sizeDelta = new Vector2(0f, trackHeight);
        AddImage(track, EstiloMenu.BotonFondoEncima).raycastTarget = false;

        // Relleno y tirador van en zonas encogidas medio tirador por cada lado,
        // para que en 0 y en 100 el tirador no se salga del carril
        RectTransform fillArea = NewRect("ZonaRelleno", rt, Vector2.zero);
        fillArea.anchorMin = new Vector2(0f, 0.5f);
        fillArea.anchorMax = new Vector2(1f, 0.5f);
        fillArea.sizeDelta = new Vector2(-handleWidth, trackHeight);

        RectTransform fill = NewRect("Relleno", fillArea, Vector2.zero);
        fill.anchorMin = Vector2.zero;
        fill.anchorMax = new Vector2(0f, 1f);
        fill.sizeDelta = new Vector2(handleWidth, 0f);   // llega hasta debajo del tirador
        AddImage(fill, EstiloMenu.Acento).raycastTarget = false;

        RectTransform handleArea = NewRect("ZonaTirador", rt, Vector2.zero);
        handleArea.anchorMin = Vector2.zero;
        handleArea.anchorMax = Vector2.one;
        handleArea.sizeDelta = new Vector2(-handleWidth, 0f);

        RectTransform handle = NewRect("Tirador", handleArea, Vector2.zero);
        handle.anchorMin = new Vector2(0f, 0.2f);
        handle.anchorMax = new Vector2(0f, 0.8f);
        handle.sizeDelta = new Vector2(handleWidth, 0f);
        Image handleImage = AddImage(handle, EstiloMenu.Texto);

        Slider slider = rt.gameObject.AddComponent<Slider>();
        slider.fillRect = fill;
        slider.handleRect = handle;
        slider.targetGraphic = handleImage;
        slider.direction = Slider.Direction.LeftToRight;
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.wholeNumbers = false;

        // Sin navegacion por teclado: si no, las flechas moverian el volumen
        // mientras el jugador navega por el menu
        slider.navigation = new Navigation { mode = Navigation.Mode.None };

        return slider;
    }

    private InputField Input(string name, string initial, Transform parent, Vector2 pos,
        Vector2 size, bool isPassword)
    {
        RectTransform rt = NewRect(name, parent, size);
        rt.anchoredPosition = pos;
        Image fondo = AddImage(rt, EstiloMenu.Campo);

        // Campo sobrio: fondo apenas visible y una linea fina debajo
        RectTransform linea = NewRect("Linea", rt, Vector2.zero);
        linea.anchorMin = new Vector2(0f, 0f);
        linea.anchorMax = new Vector2(1f, 0f);
        linea.pivot = new Vector2(0.5f, 0f);
        linea.sizeDelta = new Vector2(0f, 1f);
        linea.anchoredPosition = Vector2.zero;
        AddImage(linea, EstiloMenu.LineaCampo).raycastTarget = false;

        Text text = Label("Texto", "", rt, Vector2.zero, size - new Vector2(20f, 8f),
            16, TextAnchor.MiddleLeft, EstiloMenu.Texto);
        text.supportRichText = false;

        InputField field = rt.gameObject.AddComponent<InputField>();
        field.textComponent = text;
        field.targetGraphic = fondo;
        field.transition = Selectable.Transition.ColorTint;
        var colores = field.colors;
        colores.normalColor = Color.white;
        colores.highlightedColor = new Color(1.3f, 1.3f, 1.3f, 1f);
        colores.selectedColor = new Color(1.6f, 1.6f, 1.6f, 1f);
        colores.colorMultiplier = 1f;
        colores.fadeDuration = 0.12f;
        field.colors = colores;
        field.selectionColor = new Color(EstiloMenu.AcentoVivo.r, EstiloMenu.AcentoVivo.g, EstiloMenu.AcentoVivo.b, 0.45f);
        field.customCaretColor = true;
        field.caretColor = EstiloMenu.Texto;
        field.text = initial;
        if (isPassword) field.contentType = InputField.ContentType.Password;

        return field;
    }
    // ---------- Sonido (Wwise) ----------

    // Wwise solo reproduce sobre objetos registrados (con AkGameObj). Se crean
    // aqui como hijos del menu, que vive toda la partida.
    private GameObject Emitter(ref GameObject field, string name)
    {
        if (field == null)
        {
            field = new GameObject(name);
            field.transform.SetParent(transform, false);
            field.AddComponent<AkGameObj>();
        }
        return field;
    }

    private void PostUI(AK.Wwise.Event evt)
    {
        if (evt != null && evt.IsValid())
            evt.Post(Emitter(ref _uiEmitter, "Audio_UI"));
    }

    private void PlayClick() { PostUI(uiClick); }
    private void PlayHover() { PostUI(uiHover); }

    // Musica del menu y ambiente de partida. Solo actua en el CAMBIO
    // menu <-> partida, no cada frame. Abrir las Opciones con Escape en mitad
    // de la partida no cuenta como volver al menu.
    private void UpdateMenuAudio(bool inGame)
    {
        if (_wasInGame == inGame) return;
        _wasInGame = inGame;

        GameObject music = Emitter(ref _musicEmitter, "Audio_Musica");
        GameObject ambience = Emitter(ref _ambienceEmitter, "Audio_Ambiente");

        if (inGame)
        {
            if (menuMusicStop != null && menuMusicStop.IsValid()) menuMusicStop.Post(music);
            if (ambiencePlay != null && ambiencePlay.IsValid()) ambiencePlay.Post(ambience);
        }
        else
        {
            if (ambiencePlay != null && ambiencePlay.IsValid()) ambiencePlay.Stop(ambience, ambienceFadeOutMs);
            if (menuMusicPlay != null && menuMusicPlay.IsValid()) menuMusicPlay.Post(music);
        }
    }

    // Los sliders de Opciones movian el AudioListener de Unity, que Wwise no
    // escucha. Aqui se trasladan a Wwise: Maestro = salida general, Musica = el
    // emisor de la musica del menu (que se oye por la camara del menu).
    private void UpdateVolumes()
    {
        if (!AkUnitySoundEngine.IsInitialized()) return;

        float master = GameSettings.MasterVolume;
        if (!Mathf.Approximately(master, _appliedMaster))
        {
            AkUnitySoundEngine.SetOutputVolume(0, master);
            _appliedMaster = master;
        }

        if (_menuCamera == null) _menuCamera = FindFirstObjectByType<MenuCamera>();
        if (_menuCamera == null) return;

        float music = GameSettings.MusicVolume;
        if (!Mathf.Approximately(music, _appliedMusic))
        {
            GameObject emitter = Emitter(ref _musicEmitter, "Audio_Musica");
            AkUnitySoundEngine.SetGameObjectOutputBusVolume(
                AkUnitySoundEngine.GetAkGameObjectID(emitter),
                AkUnitySoundEngine.GetAkGameObjectID(_menuCamera.gameObject),
                music);
            _appliedMusic = music;
        }
    }
}

// Sonido al pasar el raton por encima de un boton. Se usa esto y no un
// EventTrigger porque el EventTrigger se queda con TODOS los eventos del raton
// (arrastre, rueda) y romperia el scroll de las listas.
public class UIHoverSound : MonoBehaviour, UnityEngine.EventSystems.IPointerEnterHandler
{
    public System.Action onEnter;

    public void OnPointerEnter(UnityEngine.EventSystems.PointerEventData eventData)
    {
        onEnter?.Invoke();
    }
}
