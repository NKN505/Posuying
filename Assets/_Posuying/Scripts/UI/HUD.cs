using UnityEngine;
using UnityEngine.UI;

/// <summary>Lo que la mision (Historia o Arcade) quiere que se vea en el HUD.</summary>
public struct ObjetivoHud
{
    public string titulo;        // "OBJETIVO", "NIVEL 2"...
    public string texto;
    public int metros;           // distancia al sitio, o -1
    public string cuentaTitulo;  // encima del reloj
    public float cuenta;         // segundos del reloj, o -1
    public bool urgente;         // el reloj en rojo cuando queda poco
    public string accion;        // "Coger la llave": sale con la tecla de interactuar
    public bool bloqueada;       // la accion aun no se puede hacer: sin tecla
}

// HUD de la partida: vida y estamina (abajo a la izquierda, junto al minimapa), arma
// y municion (abajo a la derecha), reticula, objetivo con su reloj, avisos de accion
// con la tecla y pantalla de abatido.
//
// Se construye solo, en su propio Canvas y por debajo de los menus. El resto del HUD
// (equipo, cinturon, minimapa, avisos) comparte el aspecto a traves de EstiloHud.
public class HUD : MonoBehaviour
{
    public Character player;

    [Header("Reticula")]
    [Tooltip("Cuatro trazos que marcan hasta donde puede desviarse la bala al disparar sin apuntar. " +
             "Al apuntar (clic derecho) desaparece: ahi ya se usan las miras del arma.")]
    public bool mostrarReticula = true;

    /// <summary>Hay un reloj arriba en el centro: los avisos se apartan.</summary>
    public static bool RelojVisible { get; private set; }

    private static readonly Vector2 AbajoIzq = Vector2.zero, AbajoDer = new Vector2(1f, 0f),
        Arriba = new Vector2(0.5f, 1f), Abajo = new Vector2(0.5f, 0f), Centro = new Vector2(0.5f, 0.5f),
        IzqMedio = new Vector2(0f, 0.5f), DerMedio = new Vector2(1f, 0.5f);

    private const float AnchoVida = 300f;

    private GameObject _raiz;
    private CanvasGroup _todo;
    private PlayerDownedState _estado;
    private Weapon _arma;
    private Camera _camara;

    void Update()
    {
        // En red el jugador no esta en la escena: lo crea el NetworkManager al conectar
        var actual = NetworkPlayer.LocalPlayer;
        if (actual != player || _estado == null)
        {
            player = actual;
            _estado = player != null ? player.GetComponent<PlayerDownedState>() : null;
            _arma = null; _camara = null;
            _vidaVista = _vidaRastro = -1f;
        }

        bool fin = MatchManager.Instance != null && MatchManager.Instance.MatchOver;
        bool ver = player != null && SalaEspera.EnJuego && !fin && !UIState.NetMenuOpen && !ModoArcade.SinMapa;
        if (_raiz == null)
        {
            if (!ver) { RelojVisible = false; return; }
            Construir();
        }

        float dt = Time.unscaledDeltaTime;
        _todo.alpha = Mathf.MoveTowards(_todo.alpha, ver ? 1f : 0f, dt * (ver ? 2.5f : 8f));
        bool activo = _todo.alpha > 0f;
        if (_raiz.activeSelf != activo) _raiz.SetActive(activo);
        if (!ver) { RelojVisible = false; return; }

        bool enPie = _estado == null || _estado.CanAct;
        ObjetivoHud objetivo = LeerObjetivo();

        Vitales(dt, enPie);
        Arma(dt, enPie);
        Reticula(dt, enPie);
        Objetivo(objetivo, dt);
        Accion(objetivo, dt, enPie);
        Abatido(dt);
    }

    void OnDestroy()
    {
        if (_raiz != null) Destroy(_raiz);
        RelojVisible = false;
    }

    // La tecla o el boton del mando; en movil, lo que pone en el boton de la pantalla
    private static string Boton(global::Accion a, string enPantalla) =>
        ControlesTactiles.Activos ? enPantalla : Controles.Nombre(a).ToUpper();

    private static ObjetivoHud LeerObjetivo()
    {
        if (ModoArcade.Activo) return ModoArcade.Instance.ParaHud();
        var mision = MisionBomba.Instance;
        return mision != null && mision.IsSpawned ? mision.ParaHud() : new ObjetivoHud { metros = -1, cuenta = -1f };
    }

    // ---------- Construccion ----------

    private void Construir()
    {
        _raiz = new GameObject("HudPartida", typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
        var canvas = _raiz.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = -10;   // por debajo de menus e inventario
        var escala = _raiz.GetComponent<CanvasScaler>();
        escala.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        escala.referenceResolution = new Vector2(1920f, 1080f);
        escala.matchWidthOrHeight = 1f;   // por altura, como lo dibujado con OnGUI
        _todo = _raiz.GetComponent<CanvasGroup>();
        _todo.alpha = 0f;
        _todo.interactable = _todo.blocksRaycasts = false;

        ConstruirAbatido();
        ConstruirVitales();
        ConstruirArma();
        ConstruirReticula();
        ConstruirObjetivo();
        ConstruirAccion();
    }

    private Transform Raiz => _raiz.transform;

    // ---------- Vida y estamina ----------

    private RectTransform _vitales, _relleno, _rastro, _aguante;
    private Image _rellenoImg, _rastroImg;
    private CanvasGroup _aguanteGrupo;
    private Text _vidaTexto;
    private CanvasGroup _vitalesGrupo;
    private float _vidaVista = -1f, _vidaRastro = -1f, _rastroDesde;
    private int _vidaEscrita = -1;

    private void ConstruirVitales()
    {
        _vitales = EstiloHud.Nodo("Vitales", Raiz, AbajoIzq, new Vector2(232f, 34f), new Vector2(AnchoVida, 80f));
        _vitalesGrupo = _vitales.gameObject.AddComponent<CanvasGroup>();
        _vidaTexto = EstiloHud.Rotulo("Vida", _vitales, AbajoIzq, new Vector2(24f, 24f), new Vector2(150f, 44f),
                                      36, TextAnchor.LowerLeft, EstiloHud.Texto);
        // Cruz de vida, hecha con dos barras
        var cruz = EstiloHud.Nodo("Cruz", _vitales, AbajoIzq, new Vector2(1f, 33f), new Vector2(16f, 16f));
        EstiloHud.Caja("H", cruz, Centro, Vector2.zero, new Vector2(16f, 5f), EstiloHud.Rojo);
        EstiloHud.Caja("V", cruz, Centro, Vector2.zero, new Vector2(5f, 16f), EstiloHud.Rojo);

        EstiloHud.Caja("Fondo", _vitales, AbajoIzq, new Vector2(-2f, 10f), new Vector2(AnchoVida + 4f, 12f), EstiloHud.FondoBarra);
        _rastroImg = EstiloHud.Caja("Rastro", _vitales, AbajoIzq, new Vector2(0f, 12f), new Vector2(AnchoVida, 8f), EstiloHud.Rojo);
        _rellenoImg = EstiloHud.Caja("Relleno", _vitales, AbajoIzq, new Vector2(0f, 12f), new Vector2(AnchoVida, 8f), EstiloHud.Hueso);
        _rastro = _rastroImg.rectTransform;
        _relleno = _rellenoImg.rectTransform;
        for (int i = 1; i < 4; i++)   // muescas en los cuartos
            EstiloHud.Caja("Muesca", _vitales, AbajoIzq, new Vector2(AnchoVida * i / 4f - 1f, 12f), new Vector2(2f, 8f), EstiloHud.FondoBarra);

        var aguante = EstiloHud.Nodo("Estamina", _vitales, AbajoIzq, Vector2.zero, new Vector2(AnchoVida, 4f));
        _aguanteGrupo = aguante.gameObject.AddComponent<CanvasGroup>();
        _aguanteGrupo.alpha = 0f;
        EstiloHud.Caja("Fondo", aguante, AbajoIzq, new Vector2(-2f, -1f), new Vector2(AnchoVida + 4f, 6f), EstiloHud.FondoBarra);
        _aguante = EstiloHud.Caja("Relleno", aguante, AbajoIzq, Vector2.zero, new Vector2(AnchoVida, 4f), EstiloHud.Ambar).rectTransform;
    }

    private void Vitales(float dt, bool enPie)
    {
        // Abatido, lo que cuenta es la barra del centro
        _vitalesGrupo.alpha = Mathf.MoveTowards(_vitalesGrupo.alpha, enPie ? 1f : 0f, dt * 4f);

        // Sin minimapa, la vida ocupa su esquina
        float x = GameSettings.MinimapEnabled ? 232f : 40f;
        if (_vitales.anchoredPosition.x != x) _vitales.anchoredPosition = new Vector2(x, 34f);

        float vida = Mathf.Max(0f, player.GetHealth());
        float f = Mathf.Clamp01(vida / Mathf.Max(1f, player.GetMaxHealth()));
        if (_vidaVista < 0f) _vidaVista = _vidaRastro = f;
        if (f < _vidaVista - 0.001f) _rastroDesde = Time.unscaledTime + 0.45f;   // el golpe se ve un momento
        // Al perder, la barra cae al instante y deja un rastro rojo; al curarse, sube poco a poco
        _vidaVista = f < _vidaVista ? f : Mathf.MoveTowards(_vidaVista, f, dt * 0.8f);
        if (_vidaRastro < _vidaVista) _vidaRastro = _vidaVista;
        else if (Time.unscaledTime > _rastroDesde) _vidaRastro = Mathf.MoveTowards(_vidaRastro, _vidaVista, dt * 0.7f);
        Ancho(_relleno, AnchoVida * _vidaVista);
        Ancho(_rastro, AnchoVida * _vidaRastro);

        Color c = EstiloHud.ColorVida(f);
        if (f <= 0.3f && enPie) c = Color.Lerp(c, EstiloMenu.Acento, 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5f));
        _rellenoImg.color = c;
        _rastroImg.color = EstiloHud.Alfa(EstiloHud.Rojo, 0.75f);
        _vidaTexto.color = f <= 0.3f ? EstiloHud.Rojo : EstiloHud.Texto;
        int v = Mathf.CeilToInt(vida);
        if (v != _vidaEscrita) { _vidaEscrita = v; _vidaTexto.text = v.ToString(); }

        // La estamina solo aparece cuando se esta usando
        float max = player.GetMaxStamina();
        float e = max > 0f ? Mathf.Clamp01(player.GetStamina() / max) : 1f;
        Ancho(_aguante, AnchoVida * e);
        _aguante.GetComponent<Image>().color = e < 0.2f ? EstiloHud.Rojo : EstiloHud.Ambar;
        _aguanteGrupo.alpha = Mathf.MoveTowards(_aguanteGrupo.alpha, e < 0.995f ? 1f : 0f, dt * (e < 0.995f ? 6f : 1.5f));
    }

    private static void Ancho(RectTransform rt, float ancho)
    {
        Vector2 t = rt.sizeDelta;
        if (Mathf.Abs(t.x - ancho) < 0.05f) return;
        t.x = ancho;
        rt.sizeDelta = t;
    }

    // ---------- Arma y municion ----------

    private const int MaxBalas = 40;
    private CanvasGroup _armaGrupo;
    private Text _cargador, _reserva, _armaNombre, _armaAviso;
    private RectTransform _recarga, _recargaFondo;
    private readonly Image[] _balas = new Image[MaxBalas];
    private int _cargadorVisto = -1, _reservaVista = -1, _capacidadVista = -1;
    private float _golpeCargador, _recargaDesde = -1f;

    private void ConstruirArma()
    {
        var a = EstiloHud.Nodo("Arma", Raiz, AbajoDer, new Vector2(-40f, 34f), new Vector2(340f, 130f));
        _armaGrupo = a.gameObject.AddComponent<CanvasGroup>();
        _reserva = EstiloHud.Rotulo("Reserva", a, AbajoDer, new Vector2(0f, 22f), new Vector2(62f, 40f),
                                    30, TextAnchor.LowerRight, EstiloHud.Suave);
        EstiloHud.Caja("Separador", a, AbajoDer, new Vector2(-74f, 28f), new Vector2(2f, 44f), EstiloHud.Rojo);
        _cargador = EstiloHud.Rotulo("Cargador", a, AbajoDer, new Vector2(-90f, 14f), new Vector2(160f, 72f),
                                     62, TextAnchor.LowerRight, EstiloHud.Texto);
        _armaNombre = EstiloHud.Rotulo("Nombre", a, AbajoDer, new Vector2(0f, 96f), new Vector2(320f, 22f),
                                       15, TextAnchor.LowerRight, EstiloHud.Suave);
        _armaAviso = EstiloHud.Rotulo("Aviso", a, AbajoDer, new Vector2(0f, 122f), new Vector2(320f, 26f),
                                      18, TextAnchor.LowerRight, EstiloHud.Rojo);
        for (int i = 0; i < MaxBalas; i++)
            _balas[i] = EstiloHud.Caja("Bala", a, AbajoDer, Vector2.zero, new Vector2(4f, 10f), EstiloHud.Texto);
        _recargaFondo = EstiloHud.Caja("RecargaFondo", a, AbajoDer, new Vector2(0f, 3f), new Vector2(200f, 4f), EstiloHud.FondoBarra).rectTransform;
        _recarga = EstiloHud.Caja("Recarga", _recargaFondo, AbajoIzq, Vector2.zero, new Vector2(0f, 4f), EstiloHud.Ambar).rectTransform;
    }

    private void Arma(float dt, bool enPie)
    {
        // El arma cambia al cambiar de arma o reaparecer: se busca la activa
        if (_arma == null || !_arma.isActiveAndEnabled)
        {
            _arma = player.GetComponentInChildren<Weapon>(false);
            _cargadorVisto = _reservaVista = _capacidadVista = -1;
            _recargaDesde = -1f;
            if (_arma != null) _armaNombre.text = EstiloMenu.Espaciado(_arma.ObjetoInventario != null ? _arma.ObjetoInventario.itemName.ToUpper() : "");
        }

        bool ver = _arma != null && enPie;
        _armaGrupo.alpha = Mathf.MoveTowards(_armaGrupo.alpha, ver ? 1f : 0f, dt * 6f);
        if (!ver) return;

        int cargador = Mathf.Max(0, Mathf.RoundToInt(_arma.GetCurrentAmmo()));
        int reserva = Mathf.Max(0, Mathf.RoundToInt(_arma.GetReserveAmmo()));
        int capacidad = Mathf.Max(1, Mathf.RoundToInt(_arma.GetCapacity()));
        bool poca = cargador <= Mathf.Max(1, capacidad / 4);

        if (cargador != _cargadorVisto || capacidad != _capacidadVista)
        {
            if (_cargadorVisto >= 0 && cargador < _cargadorVisto) _golpeCargador = 1f;
            _cargadorVisto = cargador;
            _capacidadVista = capacidad;
            _cargador.text = cargador.ToString();
            _cargador.color = cargador == 0 ? EstiloHud.Rojo : poca ? EstiloHud.Ambar : EstiloHud.Texto;

            // Una raya por bala; con cargadores grandes bastan los numeros
            bool rayas = capacidad <= MaxBalas;
            float paso = Mathf.Min(12f, 260f / capacidad), grosor = Mathf.Max(2f, paso - 3f);
            for (int i = 0; i < MaxBalas; i++)
            {
                bool usada = rayas && i < capacidad;
                _balas[i].enabled = usada;
                if (!usada) continue;
                // La que se gasta es la de la izquierda
                _balas[i].rectTransform.anchoredPosition = new Vector2(-i * paso, 0f);
                _balas[i].rectTransform.sizeDelta = new Vector2(grosor, 10f);
                _balas[i].color = i < cargador ? (poca ? EstiloHud.Ambar : EstiloHud.Hueso) : new Color(0.12f, 0.125f, 0.14f, 0.8f);
            }
        }
        if (reserva != _reservaVista)
        {
            _reservaVista = reserva;
            _reserva.text = reserva.ToString();
            _reserva.color = reserva == 0 ? EstiloHud.Rojo : EstiloHud.Suave;
        }

        // Al disparar, el numero da un golpecito
        _golpeCargador = Mathf.MoveTowards(_golpeCargador, 0f, dt * 7f);
        _cargador.rectTransform.localScale = Vector3.one * (1f + 0.07f * _golpeCargador);

        bool recargando = _arma.GetIsReloading();
        if (!recargando) _recargaDesde = -1f;
        else if (_recargaDesde < 0f) _recargaDesde = Time.time;
        if (_recargaFondo.gameObject.activeSelf != recargando) _recargaFondo.gameObject.SetActive(recargando);
        _recargaFondo.anchoredPosition = new Vector2(0f, -10f);
        if (recargando) Ancho(_recarga, 200f * Mathf.Clamp01((Time.time - _recargaDesde) / Mathf.Max(0.1f, _arma.GetReloadDuration())));

        _armaAviso.text = recargando ? "RECARGANDO" : cargador > 0 ? "" : reserva > 0
            ? "RECARGA  [" + Boton(global::Accion.Recargar, "RECARGAR") + "]" : "SIN MUNICIÓN";
        _armaAviso.color = recargando ? EstiloHud.Ambar
            : EstiloHud.Alfa(EstiloHud.Rojo, 0.7f + 0.3f * Mathf.Sin(Time.unscaledTime * 7f));
    }

    // ---------- Reticula ----------
    // El hueco no es decorativo: sale de la dispersion real del arma (grados) y del
    // campo de vision de la camara, asi que las balas caen DENTRO de los trazos.

    private CanvasGroup _reticula;
    private readonly RectTransform[] _trazos = new RectTransform[4];
    private float _radioSuave;

    private void ConstruirReticula()
    {
        var r = EstiloHud.Nodo("Reticula", Raiz, Centro, Vector2.zero, Vector2.zero);
        _reticula = r.gameObject.AddComponent<CanvasGroup>();
        _reticula.alpha = 0f;
        var sombra = new Color(0f, 0f, 0f, 0.45f);
        EstiloHud.Caja("PuntoSombra", r, Centro, Vector2.zero, new Vector2(6f, 6f), sombra, EstiloHud.Circulo);
        EstiloHud.Caja("Punto", r, Centro, Vector2.zero, new Vector2(4f, 4f), EstiloHud.Texto, EstiloHud.Circulo);
        for (int i = 0; i < 4; i++)
        {
            _trazos[i] = EstiloHud.Nodo("Trazo", r, Centro, Vector2.zero, new Vector2(2f, 10f));
            _trazos[i].pivot = new Vector2(0.5f, 0f);
            _trazos[i].localRotation = Quaternion.Euler(0f, 0f, -90f * i);
            EstiloHud.Caja("Sombra", _trazos[i], Centro, Vector2.zero, new Vector2(5f, 12f), sombra);
            EstiloHud.Caja("Raya", _trazos[i], Centro, Vector2.zero, new Vector2(3f, 10f), EstiloHud.Texto);
        }
    }

    private void Reticula(float dt, bool enPie)
    {
        bool ver = mostrarReticula && enPie && _arma != null && !_arma.GetIsAiming() && !UIState.BlocksGameplay;
        _reticula.alpha = Mathf.MoveTowards(_reticula.alpha, ver ? 0.9f : 0f, dt * 10f);
        if (_arma == null) return;

        if (_camara == null) _camara = _arma.GetComponentInParent<Camera>();
        if (_camara == null) return;

        float mitadFov = _camara.fieldOfView * 0.5f * Mathf.Deg2Rad;
        float radio = Mathf.Max(7f, Mathf.Tan(_arma.GetCurrentSpread() * Mathf.Deg2Rad) / Mathf.Tan(mitadFov) * 540f);
        // Suavizado: al agacharse o al disparar seguido se cierra y se abre de forma continua
        _radioSuave = _radioSuave <= 0f ? radio : Mathf.Lerp(_radioSuave, radio, 1f - Mathf.Exp(-18f * dt));
        for (int i = 0; i < 4; i++)
        {
            float a = i * 90f * Mathf.Deg2Rad;
            _trazos[i].anchoredPosition = new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * _radioSuave;
        }
    }

    // ---------- Objetivo y reloj ----------

    private RectTransform _objetivo, _objetivoLinea, _reloj;
    private CanvasGroup _objetivoGrupo;
    private Image _objetivoFondo;
    private Text _objetivoTitulo, _objetivoTexto, _relojTitulo, _relojTexto;
    private string _objetivoVisto = "";
    private float _objetivoDesde = -99f;
    private int _metrosVistos = -2, _relojVisto = -1;

    private void ConstruirObjetivo()
    {
        _objetivo = EstiloHud.Nodo("Objetivo", Raiz, Arriba, new Vector2(0f, -20f), new Vector2(900f, 72f));
        _objetivoGrupo = _objetivo.gameObject.AddComponent<CanvasGroup>();
        _objetivoFondo = EstiloHud.Caja("Fondo", _objetivo, Centro, Vector2.zero, new Vector2(900f, 72f), EstiloHud.Fondo, EstiloHud.Franja);
        _objetivoTitulo = EstiloHud.Rotulo("Titulo", _objetivo, Arriba, new Vector2(0f, -7f), new Vector2(800f, 18f),
                                           14, TextAnchor.MiddleCenter, EstiloMenu.AcentoTexto);
        _objetivoTexto = EstiloHud.Rotulo("Texto", _objetivo, Arriba, new Vector2(0f, -28f), new Vector2(860f, 32f),
                                          23, TextAnchor.MiddleCenter, EstiloHud.Texto);
        _objetivoLinea = EstiloHud.Caja("Linea", _objetivo, Abajo, Vector2.zero, new Vector2(0f, 2f), EstiloHud.Rojo, EstiloHud.Franja).rectTransform;

        _reloj = EstiloHud.Nodo("Reloj", Raiz, Arriba, new Vector2(0f, -96f), new Vector2(300f, 78f));
        _relojTitulo = EstiloHud.Rotulo("Titulo", _reloj, Arriba, Vector2.zero, new Vector2(300f, 18f),
                                        13, TextAnchor.MiddleCenter, EstiloHud.Suave);
        _relojTexto = EstiloHud.Rotulo("Tiempo", _reloj, Arriba, new Vector2(0f, -16f), new Vector2(300f, 60f),
                                       50, TextAnchor.MiddleCenter, EstiloHud.Texto);
    }

    private void Objetivo(ObjetivoHud o, float dt)
    {
        bool hay = !string.IsNullOrEmpty(o.texto);
        if (hay && o.texto != _objetivoVisto)
        {
            _objetivoVisto = o.texto;
            _objetivoDesde = Time.unscaledTime;
            _metrosVistos = -2;
            _objetivoTitulo.text = EstiloMenu.Espaciado(o.titulo ?? "OBJETIVO");
        }
        if (hay && o.metros != _metrosVistos)
        {
            _metrosVistos = o.metros;
            _objetivoTexto.text = o.metros < 0 ? o.texto : o.texto + "  <color=#C9A36B>" + o.metros + " m</color>";
        }

        // Al cambiar entra con fuerza (fondo y linea roja); a los segundos se queda discreto
        float t = Time.unscaledTime - _objetivoDesde;
        float entrada = EstiloMenu.Frenada(t / 0.5f), destacado = 1f - Mathf.Clamp01((t - 5f) / 1.2f);
        _objetivoGrupo.alpha = !hay ? Mathf.MoveTowards(_objetivoGrupo.alpha, 0f, dt * 4f) : entrada * Mathf.Lerp(0.78f, 1f, destacado);
        _objetivo.anchoredPosition = new Vector2(0f, -20f + (1f - entrada) * 14f);
        _objetivoFondo.color = EstiloHud.Alfa(EstiloHud.Fondo, Mathf.Lerp(0.35f, 1f, destacado));
        _objetivoLinea.sizeDelta = new Vector2(520f * EstiloMenu.Frenada(t / 0.9f) * destacado, 2f);

        RelojVisible = o.cuenta >= 0f;
        if (_reloj.gameObject.activeSelf != RelojVisible) _reloj.gameObject.SetActive(RelojVisible);
        if (!RelojVisible) return;
        // En movil la fila de botones de arriba empieza en el centro
        _reloj.anchoredPosition = new Vector2(ControlesTactiles.Activos ? -260f : 0f, -96f);
        int s = Mathf.CeilToInt(o.cuenta);
        if (s != _relojVisto)
        {
            _relojVisto = s;
            _relojTexto.text = (s / 60).ToString("00") + ":" + (s % 60).ToString("00");
            _relojTitulo.text = EstiloMenu.Espaciado(o.cuentaTitulo ?? "");
        }
        bool apurado = o.urgente && o.cuenta <= 30f;
        float latido = apurado ? Mathf.Pow(Mathf.Repeat(o.cuenta, 1f), 3f) : 0f;   // un golpe por segundo
        _relojTexto.color = apurado ? Color.Lerp(EstiloHud.Rojo, EstiloHud.Texto, latido * 0.7f) : EstiloHud.Texto;
        _relojTexto.rectTransform.localScale = Vector3.one * (1f + 0.08f * latido);
    }

    // ---------- Aviso de accion: [E] Coger la llave ----------

    private RectTransform _accion, _tecla, _accionBarra, _accionRelleno;
    private CanvasGroup _accionGrupo;
    private Text _teclaTexto, _accionTexto;
    private string _accionVista = "";

    private void ConstruirAccion()
    {
        _accion = EstiloHud.Nodo("Accion", Raiz, Abajo, new Vector2(0f, 366f), new Vector2(600f, 48f));
        _accionGrupo = _accion.gameObject.AddComponent<CanvasGroup>();
        _accionGrupo.alpha = 0f;
        EstiloHud.Caja("Fondo", _accion, Centro, Vector2.zero, new Vector2(640f, 48f), EstiloHud.Fondo, EstiloHud.Franja);
        var tecla = EstiloHud.Caja("Tecla", _accion, IzqMedio, Vector2.zero, new Vector2(36f, 36f), EstiloHud.Texto, EstiloHud.Tecla);
        _tecla = tecla.rectTransform;
        _teclaTexto = EstiloHud.Rotulo("Letra", _tecla, Centro, Vector2.zero, new Vector2(36f, 36f), 21, TextAnchor.MiddleCenter,
                                       new Color(0.05f, 0.055f, 0.07f, 1f));
        Destroy(_teclaTexto.GetComponent<Shadow>());
        _accionTexto = EstiloHud.Rotulo("Texto", _accion, IzqMedio, Vector2.zero, new Vector2(500f, 40f), 23, TextAnchor.MiddleLeft, EstiloHud.Texto);
        _accionBarra = EstiloHud.Caja("Barra", _accion, Abajo, new Vector2(0f, -12f), new Vector2(300f, 6f), EstiloHud.FondoBarra).rectTransform;
        _accionRelleno = EstiloHud.Caja("Relleno", _accionBarra, AbajoIzq, Vector2.zero, new Vector2(0f, 6f), EstiloHud.Verde).rectTransform;
    }

    private void Accion(ObjetivoHud o, float dt, bool enPie)
    {
        string texto = null;
        bool conTecla = true;
        float progreso = -1f;

        if (enPie && !UIState.BlocksGameplay)
        {
            // Levantar a un companero manda sobre todo lo demas
            var caido = _estado != null ? _estado.FindNearbyDowned() : null;
            if (caido != null)
            {
                var nombre = caido.GetComponent<PlayerName>();
                string quien = nombre != null ? nombre.Name : "tu compañero";
                bool levantando = caido.ReviveProgress > 0f;
                texto = levantando ? "Levantando a " + quien : "Mantén para levantar a " + quien;
                if (levantando) progreso = caido.ReviveProgress;
            }
            else if (!string.IsNullOrEmpty(o.accion)) { texto = o.accion; conTecla = !o.bloqueada; }
        }

        bool ver = texto != null;
        _accionGrupo.alpha = Mathf.MoveTowards(_accionGrupo.alpha, ver ? 1f : 0f, dt * 8f);
        bool barra = progreso >= 0f;
        if (_accionBarra.gameObject.activeSelf != barra) _accionBarra.gameObject.SetActive(barra);
        if (barra) Ancho(_accionRelleno, 300f * Mathf.Clamp01(progreso));
        if (!ver) return;

        string tecla = conTecla ? Boton(global::Accion.Interactuar, "USAR") : "";
        if (texto + tecla == _accionVista) return;
        _accionVista = texto + tecla;
        _accionTexto.text = texto;
        _accionTexto.color = conTecla ? EstiloHud.Texto : EstiloHud.Suave;
        _teclaTexto.text = tecla;
        _tecla.gameObject.SetActive(conTecla);
        float wTecla = conTecla ? Mathf.Max(36f, _teclaTexto.preferredWidth + 20f) : 0f, hueco = conTecla ? 14f : 0f;
        float total = wTecla + hueco + _accionTexto.preferredWidth, x = (600f - total) * 0.5f;
        _tecla.sizeDelta = new Vector2(wTecla, 36f);
        _tecla.anchoredPosition = new Vector2(x, 0f);
        _accionTexto.rectTransform.anchoredPosition = new Vector2(x + wTecla + hueco, 0f);
    }

    // ---------- Abatido o fuera de combate ----------

    private CanvasGroup _abatido;
    private Text _abatidoTitulo, _abatidoTexto, _abatidoPie;
    private RectTransform _sangre, _sangreFondo;
    private Image _sangreImg;

    private void ConstruirAbatido()
    {
        var r = EstiloHud.Nodo("Abatido", Raiz, Centro, Vector2.zero, Vector2.zero);
        r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
        _abatido = r.gameObject.AddComponent<CanvasGroup>();
        _abatido.alpha = 0f;

        var vineta = EstiloHud.Nodo("Vineta", r, Centro, Vector2.zero, Vector2.zero);
        vineta.anchorMin = Vector2.zero; vineta.anchorMax = Vector2.one;
        var img = vineta.gameObject.AddComponent<RawImage>();
        img.texture = EstiloMenu.Vineta;
        img.raycastTarget = false;

        EstiloHud.Caja("Banda", r, Centro, new Vector2(0f, 20f), new Vector2(1100f, 210f), EstiloHud.Fondo, EstiloHud.Franja);
        _abatidoTitulo = EstiloHud.Rotulo("Titulo", r, Centro, new Vector2(0f, 78f), new Vector2(900f, 70f), 58, TextAnchor.MiddleCenter, EstiloHud.Rojo);
        _sangreFondo = EstiloHud.Caja("Fondo", r, Centro, new Vector2(0f, 28f), new Vector2(364f, 10f), EstiloHud.FondoBarra).rectTransform;
        _sangreImg = EstiloHud.Caja("Relleno", _sangreFondo, IzqMedio, new Vector2(2f, 0f), new Vector2(360f, 6f), EstiloHud.Rojo);
        _sangre = _sangreImg.rectTransform;
        _abatidoTexto = EstiloHud.Rotulo("Texto", r, Centro, new Vector2(0f, -8f), new Vector2(900f, 30f), 22, TextAnchor.MiddleCenter, EstiloHud.Texto);
        _abatidoPie = EstiloHud.Rotulo("Pie", r, Centro, new Vector2(0f, -46f), new Vector2(900f, 28f), 19, TextAnchor.MiddleCenter, EstiloHud.Suave);
    }

    private void Abatido(float dt)
    {
        bool fuera = _estado != null && _estado.IsOut, caido = _estado != null && _estado.IsDowned && !fuera;
        // Fuera de combate se ve jugar a los demas: el cartel se aparta al rato
        if (!fuera) _fueraDesde = -1f; else if (_fueraDesde < 0f) _fueraDesde = Time.unscaledTime;
        bool ver = caido || (fuera && Time.unscaledTime - _fueraDesde < 5f);
        _abatido.alpha = Mathf.MoveTowards(_abatido.alpha, ver ? 1f : 0f, dt * 3f);
        if (!ver) return;

        _sangreFondo.gameObject.SetActive(caido);
        if (fuera)
        {
            _abatidoTitulo.text = "FUERA DE COMBATE";
            _abatidoTexto.text = "Tu equipo sigue luchando";
            _abatidoPie.text = "";
            return;
        }

        bool levantan = _estado.ReviveProgress > 0f;
        _abatidoTitulo.text = levantan ? "TE ESTÁN LEVANTANDO" : "ABATIDO";
        _abatidoTitulo.color = levantan ? EstiloHud.Verde : EstiloHud.Rojo;
        _sangreImg.color = _abatidoTitulo.color;
        Ancho(_sangre, 360f * Mathf.Clamp01(levantan ? _estado.ReviveProgress
                                                     : _estado.BleedRemaining / Mathf.Max(1f, _estado.bleedOutTime)));
        _abatidoTexto.text = levantan ? "Aguanta"
            : "Te desangras en " + Mathf.CeilToInt(_estado.BleedRemaining) + " s. Un compañero puede levantarte";
        int vidas = MatchManager.Instance != null ? MatchManager.Instance.Lives : 0;
        _abatidoPie.text = levantan ? "" : vidas > 0
            ? "Pulsa  <color=#EDE8E0>" + Boton(global::Accion.Recargar, "RECARGAR") + "</color>  para gastar una vida del equipo"
            : "<color=#E8695C>No quedan vidas: solo pueden levantarte</color>";
    }

    private float _fueraDesde = -1f;
}
