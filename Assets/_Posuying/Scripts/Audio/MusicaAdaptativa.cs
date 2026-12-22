using UnityEngine;
using UnityEngine.SceneManagement;

// Musica adaptativa (documento "Adaptive OST"): 9 composiciones, una por
// identidad (Urbano, Pueblo, Militar) y lugar (Calle, Interior, Especial),
// cada una con 4 secciones: Exploracion, Alerta, Combate y Peligro.
//
// En Wwise es un Music Switch Container que elige con tres States:
//   Musica_Identidad, Musica_Lugar   -> que composicion
//   Musica_Estado                    -> que seccion de esa composicion
// Las transiciones (a compas, con fundido) las hace Wwise (ver MUSICA_PROVISIONAL.md). Aqui solo se decide
// el estado de ESTE jugador y se le dice a Wwise cuando cambia.
//
// Es LOCAL: cada maquina escucha su propia situacion; nada viaja por la red.
// Subir: un ataque o una herida pasan a Combate al momento; un enemigo que solo se
// acerca pasa antes por Alerta (anticipacion). Bajar: siempre escalon a escalon
// (Peligro -> Combate -> Alerta -> Exploracion) y cada seccion suena un minimo.
//
// Se crea sola al arrancar; ajustes en Resources/Musica/AjustesMusica.
public class MusicaAdaptativa : MonoBehaviour
{
    public enum Estado { Exploracion = 0, Alerta = 1, Combate = 2, Peligro = 3 }

    private static MusicaAdaptativa _instancia;

    /// <summary>Estado que suena ahora (para depurar o la interfaz).</summary>
    public static Estado Actual => _instancia != null ? _instancia._estado : Estado.Exploracion;
    public static string IdentidadActual => _instancia != null ? _instancia._identidad : "";
    public static string LugarActual => _instancia != null ? _instancia._lugar : "";
    public static bool Sonando => _instancia != null && _instancia._sonando;

    private AjustesMusica _a;
    private bool _sonando;
    private Estado _estado = Estado.Exploracion;
    private string _identidad = "", _lugar = "";

    // Lo que dicen los sentidos, y desde cuando
    private float _ultimoCombate = -999f, _ultimaAlerta = -999f, _ultimoPeligro = -999f;
    private float _ultimoAtaque = -999f;      // dano o ataque de verdad, no solo cercania
    private float _cercaDesde = -1f;          // desde cuando hay un enemigo encima (-1 = no hay)
    private float _siguienteBarrido;
    private float _estadoDesde;               // cuando empezo la seccion que suena
    private float _vidaAnterior = -1f;
    private PlayerController _jugador;

    // Lugar con confirmacion (que cruzar una puerta no cambie la cancion)
    private string _lugarCandidato = "";
    private float _lugarCandidatoDesde;
    private float _siguienteMirada;
    private string _identidadCandidata = "";
    private float _identidadCandidataDesde;
    private string _identidadVista = "", _lugarVisto = "";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Crear()
    {
        if (_instancia != null) return;
        var go = new GameObject("MusicaAdaptativa");
        DontDestroyOnLoad(go);
        go.AddComponent<AkGameObj>();
        _instancia = go.AddComponent<MusicaAdaptativa>();
    }

    void Awake()
    {
        _a = AjustesMusica.Cargar();
    }

    void OnDestroy()
    {
        if (_instancia == this) _instancia = null;
    }

    void Update()
    {
        var jugador = NetworkPlayer.LocalPlayer;
        bool toca = jugador != null && SalaEspera.EnJuego && EnEscenaConMusica();

        if (!toca)
        {
            if (_sonando) Parar();
            _jugador = null;
            return;
        }

        if (jugador != _jugador) { _jugador = jugador; _vidaAnterior = -1f; }

        Sentir(jugador);
        Estado deseado = Decidir();
        Ubicar(jugador);

        if (!_sonando)
        {
            // Primero los estados: asi arranca ya en la seccion y cancion buenas
            _estado = deseado;
            _estadoDesde = Time.time;
            Fijar(_a.grupoEstado, _estado.ToString());
            Fijar(_a.grupoIdentidad, _identidad);
            Fijar(_a.grupoLugar, _lugar);
            _identidadVista = _identidad;
            _lugarVisto = _lugar;
            CargarBancos();
            AkUnitySoundEngine.PostEvent(_a.eventoPlay, gameObject);
            _sonando = true;
            return;
        }

        if (deseado != _estado)
        {
            _estado = deseado;
            _estadoDesde = Time.time;
            Fijar(_a.grupoEstado, _estado.ToString());
        }
    }

    private bool EnEscenaConMusica()
    {
        string escena = SceneManager.GetActiveScene().name;
        foreach (var e in _a.escenas) if (e == escena) return true;
        return false;
    }

    private void Parar()
    {
        _sonando = false;
        _estado = Estado.Exploracion;   // la siguiente partida empieza de cero
        _cercaDesde = -1f;
        AkUnitySoundEngine.ExecuteActionOnEvent(_a.eventoPlay, AkActionOnEventType.AkActionOnEventType_Stop,
            gameObject, _a.fundidoStopMs, AkCurveInterpolation.AkCurveInterpolation_Sine);
        if (!string.IsNullOrEmpty(_a.eventoStop)) AkUnitySoundEngine.PostEvent(_a.eventoStop, gameObject);
        _identidadVista = _lugarVisto = "";
    }

    // El proyecto usa bancos automaticos (uno por evento). Un AK.Wwise.Event los
    // carga solo; posteando por nombre hay que cargarlos a mano, una vez.
    private bool _bancosCargados;

    private void CargarBancos()
    {
        if (_bancosCargados) return;
        _bancosCargados = true;
        CargarBancoEvento(_a.eventoPlay);
        CargarBancoEvento(_a.eventoStop);
    }

    // Igual que hace AK.Wwise.Event: el banco trae la estructura, pero los audios
    // (.wem sueltos) solo se cargan al "preparar" el evento.
    private static void CargarBancoEvento(string evento)
    {
        if (string.IsNullOrEmpty(evento)) return;
        AkBankManager.LoadBank(evento, false, false, AkBankTypeEnum.AkBankType_Event);
        var r = AkUnitySoundEngine.PrepareEvent(AkPreparationType.Preparation_Load, new string[] { evento }, 1);
        if (r != AKRESULT.AK_Success)
            Debug.LogWarning("[Musica] PrepareEvent " + evento + " -> " + r);
    }

    private static void Fijar(string grupo, string valor)
    {
        if (!string.IsNullOrEmpty(grupo) && !string.IsNullOrEmpty(valor))
            AkUnitySoundEngine.SetState(grupo, valor);
    }

    // ---------- Que esta pasando ----------

    private void Sentir(PlayerController jugador)
    {
        float ahora = Time.time;

        // Peligro: poca vida o en el suelo
        float max = Mathf.Max(1f, jugador.GetMaxHealth());
        float vida = jugador.GetHealth();
        // Para salir hace falta algo mas de vida que para entrar: en el limite no rebota
        float umbral = _estado == Estado.Peligro ? _a.umbralVida + _a.margenVida : _a.umbralVida;
        var abatido = jugador.GetComponent<PlayerDownedState>();
        if ((abatido != null && abatido.IsDowned) || vida / max < umbral) _ultimoPeligro = ahora;

        // Combate: me han hecho dano, o he disparado o golpeado
        if (_vidaAnterior >= 0f && vida < _vidaAnterior - 0.01f) _ultimoAtaque = _ultimoCombate = ahora;
        _vidaAnterior = vida;
        if (ahora - PlayerNoise.UltimoAtaqueLocal < _a.memoriaCombate) _ultimoAtaque = _ultimoCombate = ahora;

        // Horda (Historia): la musica se pone en Alerta con el aviso, antes de verlos, y no
        // vuelve a la calma mientras dure
        var partida = MatchManager.Instance;
        if (partida != null && partida.IsSpawned &&
            (partida.FaseHorda == FaseHorda.Aviso || partida.FaseHorda == FaseHorda.Horda)) _ultimaAlerta = ahora;

        if (ahora < _siguienteBarrido) return;
        _siguienteBarrido = ahora + Barrido;

        // Enemigos: a la vista y cerca = combate; a la vista, o cerca tras una pared = alerta
        Vector3 ojos = jugador.transform.position + Vector3.up * 1.6f;
        float combate2 = _a.radioCombate * _a.radioCombate, alerta2 = _a.radioAlerta * _a.radioAlerta;
        bool encima = false, alerta = false;
        var enemigos = EnemyBehaviour.All;
        for (int i = 0; i < enemigos.Count; i++)
        {
            var e = enemigos[i];
            if (e == null || !e.IsSpawned || e.IsDead) continue;
            float d2 = (e.transform.position - jugador.transform.position).sqrMagnitude;
            bool cerca = d2 < combate2;
            if (!cerca && (alerta || d2 >= alerta2)) continue;
            alerta |= cerca;
            if (!ALaVista(ojos, e)) continue;
            alerta = true;
            if (cerca) { encima = true; break; }
        }

        if (alerta) _ultimaAlerta = ahora;
        if (!encima) _cercaDesde = -1f;
        else
        {
            if (_cercaDesde < 0f) _cercaDesde = ahora;
            if (ahora - _cercaDesde >= _a.confirmarCombate) _ultimoCombate = ahora;
        }
    }

    // A la vista: nada en medio y no perdido en la bruma
    private static bool ALaVista(Vector3 ojos, EnemyBehaviour e)
    {
        Vector3 pecho = e.transform.position + Vector3.up * 1.2f;
        if (Bruma.Tapa(ojos, pecho)) return false;
        var golpes = Physics.RaycastAll(ojos, (pecho - ojos).normalized, Vector3.Distance(ojos, pecho),
                                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        foreach (var g in golpes)
        {
            var quien = g.collider.GetComponentInParent<EnemyBehaviour>();
            if (quien == e) continue;
            if (g.collider.GetComponentInParent<PlayerController>() != null) continue;
            return false;
        }
        return true;
    }

    private const float Barrido = 0.25f;      // cada cuanto se miran los enemigos
    private const float Vigente = 0.4f;       // un aviso mas reciente que esto "esta pasando"

    private Estado Decidir()
    {
        float ahora = Time.time, enSeccion = ahora - _estadoDesde;
        Estado objetivo =
            ahora - _ultimoPeligro < Vigente ? Estado.Peligro :
            ahora - _ultimoCombate < Vigente ? Estado.Combate :
            ahora - _ultimaAlerta < Vigente ? Estado.Alerta : Estado.Exploracion;

        if (objetivo == _estado) return _estado;

        // Subir
        if (objetivo > _estado)
        {
            bool porCercania = objetivo == Estado.Combate && ahora - _ultimoAtaque >= Vigente;
            if (!porCercania || !_sonando) return objetivo;
            if (_estado == Estado.Exploracion) return Estado.Alerta;
            return enSeccion >= _a.minimoAlerta ? Estado.Combate : _estado;
        }

        // Bajar: un escalon, cuando pasa su espera y la seccion ha sonado lo suyo
        if (enSeccion < _a.minimoSeccion) return _estado;
        switch (_estado)
        {
            case Estado.Peligro: return ahora - _ultimoPeligro >= _a.salidaPeligro ? Estado.Combate : Estado.Peligro;
            case Estado.Combate: return ahora - _ultimoCombate >= _a.salidaCombate ? Estado.Alerta : Estado.Combate;
            case Estado.Alerta:  return ahora - _ultimaAlerta >= _a.salidaAlerta ? Estado.Exploracion : Estado.Alerta;
            default:             return Estado.Exploracion;
        }
    }

    // ---------- Donde estoy ----------

    private void Ubicar(PlayerController jugador)
    {
        if (Time.time < _siguienteMirada && _identidad != "") return;
        _siguienteMirada = Time.time + 0.5f;

        Vector3 pos = jugador.transform.position;
        var zona = ZonaMusical.En(pos);

        // Identidad: la de la caja o la del tercio (fuera de los tercios, la que habia)
        string identidad = _identidad;
        if (zona != null && zona.identidad != ZonaMusical.Identidad.SinCambiar) identidad = zona.identidad.ToString();
        else
        {
            int tercio = ZonaTercio.TercioEn(pos);
            if (tercio >= 1 && tercio <= _a.identidadPorTercio.Length) identidad = _a.identidadPorTercio[tercio - 1];
        }
        if (string.IsNullOrEmpty(identidad)) identidad = _a.identidadPorTercio.Length > 0 ? _a.identidadPorTercio[0] : "Urbano";

        // Lugar: la caja, o techo encima = interior comun
        string lugar;
        if (zona != null && zona.lugar != ZonaMusical.Lugar.SinCambiar) lugar = zona.lugar.ToString();
        else lugar = WwiseRoomAcoustics.GetRoom(pos, jugador.transform) == WwiseRoomSize.Outside ? "Calle" : "Interior";

        // Los dos se confirman un rato: ni una puerta ni la frontera entre tercios hacen rebotar la musica
        if (lugar != _lugarCandidato) { _lugarCandidato = lugar; _lugarCandidatoDesde = Time.time; }
        if (_lugar == "" || Time.time - _lugarCandidatoDesde >= _a.confirmarLugar) _lugar = _lugarCandidato;
        if (identidad != _identidadCandidata) { _identidadCandidata = identidad; _identidadCandidataDesde = Time.time; }
        if (_identidad == "" || Time.time - _identidadCandidataDesde >= _a.confirmarIdentidad) _identidad = _identidadCandidata;

        if (!_sonando) return;
        if (_identidad != _identidadVista) { Fijar(_a.grupoIdentidad, _identidad); _identidadVista = _identidad; }
        if (_lugar != _lugarVisto) { Fijar(_a.grupoLugar, _lugar); _lugarVisto = _lugar; }
    }
}
