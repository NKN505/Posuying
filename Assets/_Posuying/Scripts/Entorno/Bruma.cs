using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// Bruma espesa y volumetrica, al estilo del primer Silent Hill: a unas decenas de
// metros todo se pierde en un gris azulado y los enemigos salen de la nada.
//
//   - CUANTA HAY: se abre y se cierra despacio. Va con el reloj de la partida, asi
//     que todos los jugadores la ven igual de cerrada en cada momento.
//   - VOLUMEN (BrumaVolumen.cs): recorre el aire de cada pixel. Bancos que se mueven,
//     mas espesa a ras de suelo, y la luz de la luna, las linternas y los faroles se
//     ve EN la bruma, con sus sombras. Por arriba asoman el cielo y la luna.
//   - NIEBLA NORMAL: la de Unity (RenderSettings), un color liso que tapa segun la
//     distancia. Es la unica en el navegador y en calidad "Sin volumen"; con volumen
//     se queda solo para lo transparente (humo, sangre...).
//     OJO: Unity solo mete en la build los sombreadores con niebla de los tipos que
//     se le digan (Project Settings > Graphics > Fog Modes). Tiene que estar
//     "Exponential Squared", que es la de aqui: sin ella, en la build las cosas salen
//     SIN niebla contra un fondo gris liso, y en el editor se ve bien.
//   - Lo que queda mas alla de la bruma no se dibuja (no se ve, y ahorra trabajo).
//
// El aspecto se ajusta en el asset Resources/Bruma/AjustesBruma; la calidad y la
// densidad, cada jugador en Opciones > Graficos. Se crea sola al arrancar el
// juego: no hay que ponerla en ninguna escena, y la
// niebla guardada en la escena no se cambia (solo mientras se juega).
public class Bruma : MonoBehaviour
{
    private static Bruma _instancia;

    /// <summary>Hay bruma ahora mismo.</summary>
    public static bool Activa => _instancia != null && _instancia._puesta;

    /// <summary>Metros a partir de los cuales no se distingue nada.</summary>
    public static float Visibilidad => Activa ? _instancia._visibilidad : float.MaxValue;

    /// <summary>La bruma no deja ver un punto desde el otro.</summary>
    public static bool Tapa(Vector3 a, Vector3 b)
    {
        if (!Activa) return false;
        float v = _instancia._visibilidad;
        return (a - b).sqrMagnitude > v * v;
    }

    /// <summary>Lo que se distingue un punto desde el otro: 1 = nitido, 0 = perdido en la bruma.</summary>
    public static float Nitidez(Vector3 a, Vector3 b) => !Activa ? 1f :
        1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.2f, 0.8f, Vector3.Distance(a, b) / _instancia._visibilidad));

    // Con niebla "exponencial al cuadrado" de densidad d, a 2.4 / d metros solo
    // llega el 0.3 % del color de las cosas: no se distinguen del fondo.
    private const float Corte = 2.4f;

    private AjustesBruma _ajustes;
    private bool _puesta;
    private float _visibilidad = 40f, _lejos = 40f;

    // Lo que tenia la escena, para devolverlo si se apaga la bruma
    private bool _guardado;
    private bool _nieblaAntes;
    private FogMode _modoAntes;
    private Color _colorAntes;
    private float _densidadAntes;

    private struct CamaraAntes { public CameraClearFlags fondo; public Color color; public float lejos; }
    private readonly Dictionary<Camera, CamaraAntes> _camaras = new Dictionary<Camera, CamaraAntes>();
    private readonly List<Camera> _sobran = new List<Camera>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void CrearAlArrancar()
    {
        if (_instancia != null) return;
        var go = new GameObject("Bruma");
        DontDestroyOnLoad(go);
        _instancia = go.AddComponent<Bruma>();
    }

    void Awake()
    {
        _ajustes = Resources.Load<AjustesBruma>("Bruma/AjustesBruma");
        // En el navegador no se puede: alli, solo la niebla normal
        if (_ajustes != null && Plataforma.HayBrumaVolumetrica) _volumen = new BrumaVolumen(_ajustes);
        // Cada escena trae su propia niebla: al cambiar se empieza de cero
        SceneManager.activeSceneChanged += AlCambiarDeEscena;
    }

    void OnEnable() { RenderPipelineManager.beginCameraRendering += AntesDePintar; }
    void OnDisable() { RenderPipelineManager.beginCameraRendering -= AntesDePintar; }

    void OnDestroy()
    {
        SceneManager.activeSceneChanged -= AlCambiarDeEscena;
        if (_volumen != null) _volumen.Soltar();
    }

    private void AlCambiarDeEscena(Scene antes, Scene ahora)
    {
        _guardado = false; _puesta = false; _camaras.Clear();
    }

    // LateUpdate: despues de que cada script haya encendido o apagado su camara
    void LateUpdate()
    {
        bool toca = _ajustes != null && _ajustes.activa && EnEscenaConBruma();
        if (!toca)
        {
            if (_puesta) Quitar();
            return;
        }

        if (!_guardado)
        {
            _nieblaAntes = RenderSettings.fog;
            _modoAntes = RenderSettings.fogMode;
            _colorAntes = RenderSettings.fogColor;
            _densidadAntes = RenderSettings.fogDensity;
            _guardado = true;
        }
        _puesta = true;

        // Se abre y se cierra despacio y sin patron reconocible.
        // OJO: todo a prueba de valores raros. Si el reloj de red llega mal (NaN,
        // infinito o enorme), el ruido sale NaN, la densidad tambien, y la niebla
        // NaN pinta TODO del color de la bruma: no se ve nada salvo la interfaz.
        double reloj = Reloj();
        float ritmo = 1f / Mathf.Max(5f, _ajustes.segundosDeCambio);
        float x = (float)((reloj * ritmo) % 10000.0);   // Perlin pierde precision con numeros grandes
        float ruido = Mathf.PerlinNoise(x, 7.3f);
        if (!EsNumero(ruido)) { AvisarUnaVez(ref _avisoReloj, "reloj de la partida no valido (" + reloj + ")"); ruido = 0.5f; }
        float cerrada = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(ruido));

        float visibilidad = Mathf.Lerp(_ajustes.visibilidadMaxima, _ajustes.visibilidadMinima, cerrada)
                          * GameSettings.FogVisibilityFactor;
        // En el menu (aun sin personaje) la bruma es mas cerrada: las calles se pierden
        // antes y el fondo gana misterio. Al entrar en partida hay un fundido a negro.
        if (NetworkPlayer.LocalPlayer == null) visibilidad *= _conVolumen ? 0.85f : 0.62f;
        visibilidad *= ModoTwitch.FactorBruma;   // el chat puede cerrarla o abrirla un rato
        // En el plato de la sala de espera manda el plato
        if (EnPlato) visibilidad = _platoVisibilidad;
        if (!EsNumero(visibilidad) || visibilidad < 1f)
        {
            AvisarUnaVez(ref _avisoVisibilidad, "visibilidad no valida (" + visibilidad + ")");
            visibilidad = Mathf.Max(1f, _ajustes.visibilidadMaxima);
        }
        _visibilidad = visibilidad;

        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = ColorActual;
        RenderSettings.fogDensity = Corte / _visibilidad;

        PonerCamaras();
        PrepararVolumen();
        if (Debug.isDebugBuild) Diagnostico(reloj);
    }

    private static bool EsNumero(float v) => !float.IsNaN(v) && !float.IsInfinity(v);

    // ---------- Plato de la sala de espera ----------
    // Mientras se ve la sala, su plato (lejos del mapa) pide su propia bruma: mas
    // oscura y a la distancia justa para que el suelo se funda con el fondo. Hay
    // que pedirlo cada fotograma; si se deja de pedir, vuelve la del mapa.

    private static int _platoFotograma = -10;
    private static Color _platoColor;
    private static float _platoVisibilidad = 26f, _platoSuelo;

    public static void Plato(Color color, float visibilidad, float suelo)
    {
        _platoFotograma = Time.frameCount;
        _platoColor = color;
        _platoVisibilidad = Mathf.Max(2f, visibilidad);
        _platoSuelo = suelo;
    }

    /// <summary>Se esta viendo el plato de la sala de espera.</summary>
    public static bool EnPlato => Time.frameCount - _platoFotograma <= 1;

    private Color ColorActual => EnPlato ? _platoColor : _ajustes.color;

    private bool _avisoReloj, _avisoVisibilidad;

    private static void AvisarUnaVez(ref bool avisado, string que)
    {
        if (avisado) return;
        avisado = true;
        Debug.LogWarning("[Bruma] " + que + ": se usa un valor seguro");
    }

    // Solo en builds de desarrollo: cada 10 s, el estado de la niebla y de las camaras
    private float _proximoDiagnostico;

    private void Diagnostico(double reloj)
    {
        if (Time.unscaledTime < _proximoDiagnostico) return;
        _proximoDiagnostico = Time.unscaledTime + 10f;

        var red = NetworkManager.Singleton;
        string horaRed = red != null && red.IsListening ? red.ServerTime.Time.ToString() : "-";
        var sb = new System.Text.StringBuilder("[Bruma] horaRed=" + horaRed + " reloj=" + reloj + " visibilidad=" + _visibilidad +
                                               " densidad=" + RenderSettings.fogDensity + " modo=" + RenderSettings.fogMode);
        foreach (var c in Camera.allCameras)
            sb.Append(" | " + c.name + " prof=" + c.depth + " cerca=" + c.nearClipPlane + " lejos=" + c.farClipPlane +
                      " fondo=" + c.clearFlags + " mascara=" + c.cullingMask + " pos=" + c.transform.position +
                      (c.targetTexture != null ? " (a textura)" : ""));
        Debug.Log(sb.ToString());
    }

    private bool EnEscenaConBruma()
    {
        string escena = SceneManager.GetActiveScene().name;
        foreach (string nombre in _ajustes.escenas)
            if (nombre == escena) return true;
        return false;
    }

    // El reloj de la partida es el mismo en todas las maquinas
    private static double Reloj()
    {
        var red = NetworkManager.Singleton;
        if (red == null || !red.IsListening) return Time.time;
        double t = red.ServerTime.Time;
        // Recien conectado (o con una medida de red rara) puede venir mal: entonces el local
        if (double.IsNaN(t) || double.IsInfinity(t) || t < 0 || t > 1e9)
        {
            if (!_avisoRelojRed) { _avisoRelojRed = true; Debug.LogWarning("[Bruma] hora de red no valida (" + t + "): se usa la local"); }
            return Time.time;
        }
        return t;
    }

    private static bool _avisoRelojRed;

    // ---------- Camaras: cielo tapado y distancia recortada ----------
    // Con volumen el cielo lo pinta el propio volumen, asi que da igual lo que haya de fondo.

    private void PonerCamaras()
    {
        // Margen sobre la visibilidad mas larga posible, fijo, para que el corte no vaya y venga
        float lejos = _ajustes.visibilidadMaxima * GameSettings.FogVisibilityFactor * 1.15f * Mathf.Max(1f, ModoTwitch.FactorBruma);
        if (EnPlato) lejos = Mathf.Max(lejos, _platoVisibilidad * 1.2f);
        _lejos = lejos;

        foreach (var camara in Camera.allCameras)
        {
            if (camara.targetTexture != null) continue;   // las que pintan en una textura

            if (!_camaras.TryGetValue(camara, out CamaraAntes antes))
            {
                // Las que no pintan el cielo (la de las manos) se dejan como estan
                if (camara.clearFlags != CameraClearFlags.Skybox) continue;
                antes = new CamaraAntes { fondo = camara.clearFlags, color = camara.backgroundColor, lejos = camara.farClipPlane };
                _camaras[camara] = antes;
            }

            if (_ajustes.taparCielo || _conVolumen)
            {
                camara.clearFlags = CameraClearFlags.SolidColor;
                camara.backgroundColor = ColorActual;
            }
            else camara.clearFlags = antes.fondo;

            camara.farClipPlane = _ajustes.recortarDistancia ? Mathf.Min(antes.lejos, lejos) : antes.lejos;
        }

        // Camaras destruidas: fuera de la lista
        _sobran.Clear();
        foreach (var par in _camaras) if (par.Key == null) _sobran.Add(par.Key);
        foreach (var camara in _sobran) _camaras.Remove(camara);
    }

    private void Quitar()
    {
        _puesta = false;
        if (_guardado)
        {
            RenderSettings.fog = _nieblaAntes;
            RenderSettings.fogMode = _modoAntes;
            RenderSettings.fogColor = _colorAntes;
            RenderSettings.fogDensity = _densidadAntes;
        }
        foreach (var par in _camaras)
        {
            if (par.Key == null) continue;
            par.Key.clearFlags = par.Value.fondo;
            par.Key.backgroundColor = par.Value.color;
            par.Key.farClipPlane = par.Value.lejos;
        }
        _camaras.Clear();
        _conVolumen = false;
    }

    // ---------- Volumen ----------

    private BrumaVolumen _volumen;
    private bool _conVolumen;
    private float _suelo;

    private void PrepararVolumen()
    {
        int calidad = Mathf.Clamp(GameSettings.FogQuality, 0, 3);
        _conVolumen = calidad > 0 && _volumen != null && _volumen.Disponible;
        if (!_conVolumen) return;

        _volumen.Preparar(new BrumaVolumen.Momento
        {
            visibilidad = _visibilidad,
            alcance = Mathf.Min(_lejos, _visibilidad * 1.3f),
            suelo = Suelo(),
            color = ColorActual,
            plato = EnPlato,
            alturas = AspectoVisual.HayAlturas,
            calidad = calidad,
        });
    }

    // El suelo desde el que se cuenta la altura de la bruma: el que pisa quien mira. El mapa
    // tiene desniveles y no hay uno unico. Se sigue despacio, para que saltar no la mueva.
    private float Suelo()
    {
        if (EnPlato) return _suelo = _platoSuelo;
        Camera camara = Camera.main;
        if (camara == null) return _suelo;
        float y = camara.transform.position.y - 1.6f;
        return _suelo = Mathf.Abs(y - _suelo) > 4f ? y : Mathf.Lerp(_suelo, y, 1f - Mathf.Exp(-Time.deltaTime));
    }

    private void AntesDePintar(ScriptableRenderContext _, Camera camara)
    {
        if (_puesta && _conVolumen && _camaras.ContainsKey(camara)) _volumen.Pintar(camara);
    }
}
