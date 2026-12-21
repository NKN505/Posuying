using UnityEngine;
using UnityEngine.SceneManagement;

// Musica adaptativa (documento "Adaptive OST"): 9 composiciones, una por
// identidad (Urbano, Pueblo, Militar) y lugar (Calle, Interior, Especial),
// cada una con 4 secciones: Exploracion, Alerta, Combate y Peligro.
//
// En Wwise es un Music Switch Container que elige con tres States:
//   Musica_Identidad, Musica_Lugar   -> que composicion
//   Musica_Estado                    -> que seccion de esa composicion
// Las transiciones (a compas, con fundido) las hace Wwise. Aqui solo se decide
// el estado de ESTE jugador y se le dice a Wwise cuando cambia.
//
// Es LOCAL: cada maquina escucha su propia situacion; nada viaja por la red.
// Sube de golpe y baja escalon a escalon (Peligro -> Combate -> Alerta ->
// Exploracion), con esperas, para que no rebote entre secciones.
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
    private float _vidaAnterior = -1f;
    private PlayerController _jugador;

    // Lugar con confirmacion (que cruzar una puerta no cambie la cancion)
    private string _lugarCandidato = "";
    private float _lugarCandidatoDesde;
    private float _siguienteMirada;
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
        var abatido = jugador.GetComponent<PlayerDownedState>();
        if ((abatido != null && abatido.IsDowned) || vida / max < _a.umbralVida) _ultimoPeligro = ahora;

        // Combate: me han hecho dano, he disparado o golpeado, o tengo uno encima
        if (_vidaAnterior >= 0f && vida < _vidaAnterior - 0.01f) _ultimoCombate = ahora;
        _vidaAnterior = vida;
        if (ahora - PlayerNoise.UltimoAtaqueLocal < _a.memoriaCombate) _ultimoCombate = ahora;

        Vector3 ojos = jugador.transform.position + Vector3.up * 1.6f;
        float combate2 = _a.radioCombate * _a.radioCombate, alerta2 = _a.radioAlerta * _a.radioAlerta;
        var enemigos = EnemyBehaviour.All;
        for (int i = 0; i < enemigos.Count; i++)
        {
            var e = enemigos[i];
            if (e == null || !e.IsSpawned || e.IsDead) continue;
            Vector3 d = e.transform.position - jugador.transform.position;
            float d2 = d.sqrMagnitude;
            if (d2 < combate2) { _ultimoCombate = ahora; _ultimaAlerta = ahora; break; }
            if (d2 < alerta2 && ahora - _ultimaAlerta > 0.5f && ALaVista(ojos, e))
                _ultimaAlerta = ahora;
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

    // Sube al momento; baja de uno en uno cuando pasa su tiempo de espera
    private Estado Decidir()
    {
        float ahora = Time.time;
        Estado objetivo =
            ahora - _ultimoPeligro < 0.1f ? Estado.Peligro :
            ahora - _ultimoCombate < 0.1f ? Estado.Combate :
            ahora - _ultimaAlerta < 0.1f ? Estado.Alerta : Estado.Exploracion;

        if (objetivo >= _estado) return objetivo;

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

        // El lugar se confirma un rato; la identidad cambia al momento (cruzar de tercio es claro)
        if (lugar != _lugarCandidato) { _lugarCandidato = lugar; _lugarCandidatoDesde = Time.time; }
        if (_lugar == "" || Time.time - _lugarCandidatoDesde >= _a.confirmarLugar) _lugar = _lugarCandidato;
        _identidad = identidad;

        if (!_sonando) return;
        if (_identidad != _identidadVista) { Fijar(_a.grupoIdentidad, _identidad); _identidadVista = _identidad; }
        if (_lugar != _lugarVisto) { Fijar(_a.grupoLugar, _lugar); _lugarVisto = _lugar; }
    }
}
