using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

// Modo Arcade: mapas generados. Lleva la partida entera de ese modo:
//   1. Buscar 2 o 3 llaves repartidas por el mapa.
//   2. Volver a la salida y abrirla: hay que aguantar una horda.
//   3. Salir todos juntos. Tres niveles, cada uno con su ambiente (urbano, pueblo,
//      militar) y su mapa; al terminar el tercero se gana.
//
// El anfitrion elige una semilla y la comparte; cada maquina construye el mapa por
// su cuenta (MapaArcade). Nadie juega hasta tener el suyo hecho, y los enemigos
// esperan a que lo tengan todos.
//
// Autoridad del servidor. Va en el mismo objeto que MatchManager (tiene NetworkObject).
public class ModoArcade : NetworkBehaviour
{
    public static ModoArcade Instance { get; private set; }

    public enum Fase { Llaves = 0, Resistir = 1, Abierta = 2 }

    /// <summary>Lo que se ha elegido en el menu al crear la partida.</summary>
    public static bool Elegido;

    /// <summary>La partida actual es de Arcade.</summary>
    public static bool Activo => Instance != null && Instance.IsSpawned && Instance.netActivo.Value;

    /// <summary>Todavia hay alguien sin el mapa hecho: que no salgan enemigos (servidor).</summary>
    public static bool Preparando => Activo && !Instance._todosListos;

    /// <summary>En esta maquina la partida ha empezado pero el mapa aun no esta: no se juega.</summary>
    public static bool SinMapa => Activo && SalaEspera.EnJuego && (!Instance.MapaListo || !Instance._colocado);

    public const int Niveles = 3;

    [Tooltip("Llaves que hay que encontrar en cada nivel")]
    public int[] llavesPorNivel = { 2, 3, 3 };
    [Tooltip("Segundos de horda que hay que aguantar en cada nivel antes de que se abra la salida")]
    public float[] resistirPorNivel = { 45f, 60f, 75f };
    [Tooltip("A que distancia se coge una llave o se acciona la salida")]
    public float alcance = 2.6f;
    [Tooltip("Radio alrededor de la salida en el que tienen que estar todos para salir")]
    public float radioSalida = 7f;
    [Tooltip("Como mucho se espera esto a quien tarde en generar el mapa")]
    public float esperaMaxima = 45f;
    [Tooltip("0 = al azar. Otro numero: siempre ese mapa (para pruebas)")]
    public int semillaFija = 0;

    [Header("Objetos por el mapa, para un jugador")]
    public int balas = 6;
    public int cartuchos = 3;
    public int botiquines = 2;
    [Tooltip("Cuanto suben por cada jugador de mas")]
    public float botinPorJugador = 0.4f;
    [Tooltip("Enemigos que vigilan el alijo")]
    public int vigilantes = 5;

    private readonly NetworkVariable<bool> netActivo = new NetworkVariable<bool>();
    private readonly NetworkVariable<int> netSemilla = new NetworkVariable<int>();
    private readonly NetworkVariable<int> netNivel = new NetworkVariable<int>(1);
    private readonly NetworkVariable<int> netFase = new NetworkVariable<int>();
    private readonly NetworkVariable<int> netCogidas = new NetworkVariable<int>();     // un bit por llave
    private readonly NetworkVariable<bool> netBotin = new NetworkVariable<bool>();    // los objetos de este nivel ya estan puestos
    private readonly NetworkVariable<double> netSeAbre = new NetworkVariable<double>();

    public int Nivel => netNivel.Value;
    public Fase FaseActual => (Fase)netFase.Value;
    public int LlavesCogidas => Bits(netCogidas.Value);
    public int LlavesTotales => llavesPorNivel[Mathf.Clamp(Nivel, 1, llavesPorNivel.Length) - 1];
    public bool MapaListo => _mapa != null && _mapa.Listo && _mapaDe == Clave;
    public float SegundosParaAbrir => FaseActual == Fase.Resistir && NetworkManager != null
        ? Mathf.Max(0f, (float)(netSeAbre.Value - NetworkManager.ServerTime.Time)) : 0f;

    // Que mapa toca: cambia con la semilla y con el nivel
    private long Clave => ((long)netSemilla.Value << 8) | (uint)netNivel.Value;

    /// <summary>El mapa generado en el que se esta jugando; 0 en Historia.</summary>
    public static long MapaActual => Activo ? Instance.Clave : 0;

    private MapaArcade _mapa;
    private long _mapaDe = -1;
    private bool _construyendo, _colocado, _todosListos;
    private float _esperandoDesde, _sinTodos;
    private Vector3? _quieto;
    private readonly HashSet<ulong> _listos = new HashSet<ulong>();
    private long _listosDe = -1;
    private readonly List<GameObject> _llavesVista = new List<GameObject>();
    private Light _luzSalida;

    // Lo que faltaba para abrirse la salida, por si a esta maquina le toca seguir de anfitrion
    private float _faltan;

    void Awake() => Instance = this;

    // ---------- Red ----------

    public override void OnNetworkSpawn()
    {
        if (IsServer)
        {
            // El modo de una partida online va escrito en la propia sesion. Lo elegido en el
            // menu de ESTA maquina solo vale si la partida la crea ella.
            bool arcade = OnlineSession.SesionArcade ?? Elegido;
            if (OnlineSession.SigueLaPartida && netActivo.Value == arcade)
            {
                // Se ha ido el anfitrion y seguimos nosotros: el mapa, el nivel y las llaves son
                // los que mando el. Solo cambia el reloj de la red, que vuelve a empezar.
                netSeAbre.Value = NetworkManager.ServerTime.Time + _faltan;
                // Sin foto de lo que habia en ESTE mapa, sus objetos se ponen otra vez
                if (arcade && !WorldRestorer.HayFotoDe(Clave)) netBotin.Value = false;
                var horda = arcade && FaseActual == Fase.Resistir ? FindFirstObjectByType<HordeDirector>() : null;
                if (horda != null) horda.Forzar(_faltan);
            }
            else
            {
                netActivo.Value = arcade;
                netNivel.Value = 1;
                netFase.Value = 0;
                netCogidas.Value = 0;
                netBotin.Value = false;
                netSemilla.Value = SemillaNueva();
            }
        }
        _colocado = false;
    }

    public override void OnNetworkDespawn()
    {
        _todosListos = false;
        _listos.Clear();
        StopAllCoroutines();   // si se estaba construyendo, se deja a medias
        _construyendo = false;
        QuitarMapa();
    }

    public override void OnDestroy()
    {
        QuitarMapa();
        base.OnDestroy();
    }

    private int SemillaNueva() => semillaFija != 0 ? semillaFija : Random.Range(1, int.MaxValue);

    void Update()
    {
        if (!Activo) return;
        _faltan = SegundosParaAbrir;

        if (_mapaDe != Clave && !_construyendo) StartCoroutine(Construir());
        ColocarmeSiToca();

        if (IsServer) Servidor();
        if (!MapaListo) return;

        ActualizarVista();
        if (SalaEspera.EnJuego && !UIState.BlocksGameplay && Controles.Pulsado(Accion.Interactuar) && Cerca() != 0)
            AccionarServerRpc();
    }

    // ---------- El mapa ----------

    private IEnumerator Construir()
    {
        _construyendo = true;
        long clave = Clave;
        QuitarMapa();
        _colocado = false;
        yield return null;

        _mapa = MapaArcade.Crear();
        yield return _mapa.Construir(netSemilla.Value, netNivel.Value, LlavesTotales, IsServer);
        _construyendo = false;
        if (_mapa == null) yield break;

        // Si por lo que sea algo queda inaccesible, el anfitrion cambia de mapa
        if (IsServer && !_mapa.RutasBien && semillaFija == 0 && clave == Clave)
        {
            Debug.LogWarning("[Arcade] Semilla " + netSemilla.Value + " descartada: hay sitios sin ruta");
            netSemilla.Value = SemillaNueva();
            yield break;
        }

        _mapaDe = clave;
        PonerVista();
        if (clave == Clave) MapaListoServerRpc(clave);
    }

    private void QuitarMapa()
    {
        foreach (var g in _llavesVista) if (g != null) Destroy(g);
        _llavesVista.Clear();
        if (_mapa != null) Destroy(_mapa.gameObject);
        _mapa = null;
        _mapaDe = -1;
    }

    // Con la partida empezada y el mapa hecho, cada uno se lleva a su punto. Mientras
    // tanto se queda quieto: no hay suelo debajo.
    private void ColocarmeSiToca()
    {
        var yo = NetworkPlayer.LocalPlayer;
        if (yo == null || !SalaEspera.EnJuego) { _colocado = false; _quieto = null; return; }
        if (_colocado && MapaListo) return;

        if (!MapaListo)
        {
            if (_quieto == null) _quieto = yo.transform.position;
            yo.TeleportarA(_quieto.Value, yo.transform.eulerAngles.y);   // clavado en el sitio
            return;
        }

        _quieto = null;
        // Solo ha cambiado el anfitrion: cada uno sigue donde estaba
        if (NetworkPlayer.VolverASuSitio(yo, Clave))
        {
            _colocado = true;
            Fundido.DesdeNegro(0.8f);
            return;
        }
        Transform sp = SpawnManager.Instance != null ? SpawnManager.Instance.GetSpawnPoint() : null;
        if (sp == null) return;
        // Cada uno en un hueco distinto alrededor del punto
        Vector3 hueco = Quaternion.Euler(0f, yo.OwnerClientId * 90f, 0f) * Vector3.forward * 0.9f;
        yo.TeleportarA(sp.position + hueco, sp.eulerAngles.y);
        _colocado = true;
        Fundido.DesdeNegro(0.8f);
        if (Nivel == 1) Notifications.Show("Busca la luz azul: hay un alijo vigilado");
        Notifications.Show("Nivel " + Nivel + " de " + Niveles + ": encuentra " + LlavesTotales + " llaves");
    }

    [ServerRpc(RequireOwnership = false)]
    private void MapaListoServerRpc(long clave, ServerRpcParams rpc = default)
    {
        if (clave != Clave) return;
        if (_listosDe != clave) { _listos.Clear(); _listosDe = clave; }
        _listos.Add(rpc.Receive.SenderClientId);
    }

    // ---------- Servidor ----------

    private void Servidor()
    {
        // Esperar a que todos tengan el mapa (con un tope, por si alguien se cuelga)
        if (_listosDe != Clave) { _todosListos = false; _esperandoDesde = Time.time; }
        else if (!_todosListos)
        {
            bool faltan = false;
            foreach (ulong id in NetworkManager.ConnectedClientsIds) if (!_listos.Contains(id)) faltan = true;
            if (!faltan || Time.time - _esperandoDesde > esperaMaxima)
            {
                _todosListos = true;
                if (ProgresoTercios.Instance != null) ProgresoTercios.Instance.Restaurar(netNivel.Value);
            }
        }
        if (!_todosListos || !MapaListo || !SalaEspera.EnJuego) return;
        if (MatchManager.Instance != null && MatchManager.Instance.MatchOver) return;
        if (!netBotin.Value) PonerBotin();

        if (FaseActual == Fase.Resistir)
        {
            if (NetworkManager.ServerTime.Time >= netSeAbre.Value)
            {
                netFase.Value = (int)Fase.Abierta;
                AvisarClientRpc("¡La salida está abierta! Salid todos juntos");
            }
        }
        else if (FaseActual == Fase.Abierta) ComprobarSalida();
    }

    // Salen cuando todos los que siguen en pie estan en la salida
    private void ComprobarSalida()
    {
        int enPie = 0, dentro = 0;
        foreach (var p in NetworkPlayer.AllPlayers)
        {
            if (p == null || p.GetComponent<NetworkPlayer>() == null) continue;
            var estado = p.GetComponent<PlayerDownedState>();
            if (estado != null && !estado.CanAct) continue;
            enPie++;
            if (Plana(p.transform.position, _mapa.PuntoSalida) <= radioSalida) dentro++;
        }
        // Un momento de margen: que no se corte al rozar el borde
        _sinTodos = enPie > 0 && dentro == enPie ? _sinTodos + Time.deltaTime : 0f;
        if (_sinTodos < 1f) return;
        _sinTodos = 0f;

        if (netNivel.Value >= Niveles)
        {
            Ganar();
            return;
        }
        PasarA(netNivel.Value + 1);
    }

    /// <summary>Se acaba aqui, con los resultados en la misma partida: desde ahi se puede jugar otra vez.</summary>
    public void Ganar()
    {
        if (!IsServer || !Activo || MatchManager.Instance == null || MatchManager.Instance.MatchOver) return;
        MatchManager.Instance.DeclararVictoria("Habéis superado los " + Niveles + " niveles");
        LimpiarMapa();
    }

    // Municion y botiquines repartidos, y el alijo con sus vigilantes
    private void PonerBotin()
    {
        netBotin.Value = true;
        var catalogo = CatalogoObjetosSoltados.Instance;
        if (catalogo == null) return;

        int jugadores = 0;
        foreach (var p in NetworkPlayer.AllPlayers) if (p != null && p.GetComponent<NetworkPlayer>() != null) jugadores++;
        float mas = 1f + botinPorJugador * Mathf.Max(0, jugadores - 1);
        var plano = _mapa.Plano;
        PonerObjetos(catalogo, catalogo.municion, plano.balas, Mathf.RoundToInt(balas * mas));
        PonerObjetos(catalogo, catalogo.cartuchos, plano.cartuchos, Mathf.RoundToInt(cartuchos * mas));
        PonerObjetos(catalogo, catalogo.botiquin, plano.botiquines, Mathf.RoundToInt(botiquines * mas));
        if (plano.alijo == null) return;

        Vector3 centro = plano.alijo.Value;
        var premio = new[] { catalogo.municion, catalogo.cartuchos, catalogo.municion, catalogo.botiquin };
        for (int k = 0; k < premio.Length; k++)
            PonerObjeto(catalogo, premio[k], centro + Quaternion.Euler(0f, k * 90f + 45f, 0f) * Vector3.forward * 1f);

        var horda = FindFirstObjectByType<HordeDirector>();
        if (horda == null || !horda.active) return;
        int n = Mathf.RoundToInt(vigilantes * mas);
        for (int k = 0; k < n; k++)
        {
            Vector3 p = _mapa.AEscena(centro) + Quaternion.Euler(0f, k * 360f / n, 0f) * Vector3.forward * Random.Range(2.2f, 3.8f);
            if (UnityEngine.AI.NavMesh.SamplePosition(p, out var hit, 3f, UnityEngine.AI.NavMesh.AllAreas)) horda.PonerVigilante(hit.position);
        }
    }

    private void PonerObjetos(CatalogoObjetosSoltados catalogo, ObjetoSoltado prefab, List<Vector3> sitios, int cuantos)
    {
        for (int k = 0; k < sitios.Count && k < cuantos; k++) PonerObjeto(catalogo, prefab, sitios[k]);
    }

    private void PonerObjeto(CatalogoObjetosSoltados catalogo, ObjetoSoltado prefab, Vector3 sitio)
    {
        var o = catalogo.Soltar(prefab, _mapa.AEscena(sitio));
        if (o != null) o.segundosDeVida = 0f;   // estos esperan a que alguien los encuentre
    }

    private void PasarA(int nivel)
    {
        LimpiarMapa();
        _todosListos = false;
        netFase.Value = 0;
        netCogidas.Value = 0;
        netBotin.Value = false;
        netSemilla.Value = SemillaNueva();
        netNivel.Value = nivel;

        // Los caidos vuelven al empezar un nivel
        foreach (var p in NetworkPlayer.AllPlayers)
        {
            if (p == null) continue;
            var estado = p.GetComponent<PlayerDownedState>();
            if (estado != null && !estado.CanAct) estado.ResetForNewMatch();
            // Su mochila se ha ido con el mapa: que no se quede sin armas
            var inventario = p.GetComponent<Inventory>();
            if (inventario != null) inventario.DarEquipoInicial();
        }
    }

    // Enemigos y objetos del suelo del mapa que se va a quitar
    private static void LimpiarMapa()
    {
        foreach (var e in FindObjectsByType<EnemyBehaviour>(FindObjectsSortMode.None))
            if (e != null && e.NetworkObject != null && e.NetworkObject.IsSpawned) Destroy(e.gameObject);
        foreach (var o in FindObjectsByType<ObjetoSoltado>(FindObjectsSortMode.None))
            if (o != null && o.NetworkObject != null && o.NetworkObject.IsSpawned) o.NetworkObject.Despawn(true);
        var especiales = FindFirstObjectByType<DirectorEspeciales>();
        if (especiales != null) especiales.Reiniciar();
        var horda = FindFirstObjectByType<HordeDirector>();
        if (horda != null) horda.OlvidarVigilantes();
        if (NpcDirector.Instance != null) NpcDirector.Instance.RemoveAll();
    }

    /// <summary>Partida nueva desde el nivel 1, con otro mapa (lo llama MatchManager).</summary>
    public void Reiniciar()
    {
        if (IsServer && Activo) PasarA(1);
    }

    // ---------- Llaves y salida ----------

    // Que tiene a mano el jugador local: 0 nada, 1 una llave, 2 la salida
    private int Cerca()
    {
        var yo = NetworkPlayer.LocalPlayer;
        if (yo == null || !MapaListo) return 0;
        var estado = yo.GetComponent<PlayerDownedState>();
        if (estado != null && !estado.CanAct) return 0;
        if (LlaveCerca(yo.transform.position, alcance) >= 0) return 1;
        return FaseActual == Fase.Llaves && Plana(yo.transform.position, _mapa.PuntoSalida) <= alcance + 1.5f ? 2 : 0;
    }

    private int LlaveCerca(Vector3 pos, float radio)
    {
        for (int k = 0; k < _mapa.Plano.llaves.Count; k++)
            if ((netCogidas.Value & (1 << k)) == 0 &&
                Plana(pos, _mapa.AEscena(_mapa.Plano.llaves[k])) <= radio) return k;
        return -1;
    }

    [ServerRpc(RequireOwnership = false)]
    private void AccionarServerRpc(ServerRpcParams rpc = default)
    {
        if (!MapaListo || !SalaEspera.EnJuego) return;
        foreach (var p in NetworkPlayer.AllPlayers)
        {
            if (p == null || p.OwnerClientId != rpc.Receive.SenderClientId || p.GetComponent<NetworkPlayer>() == null) continue;
            var estado = p.GetComponent<PlayerDownedState>();
            if (estado != null && !estado.CanAct) return;

            // Un poco mas de margen que en el cliente, por el retraso de la red
            int k = LlaveCerca(p.transform.position, alcance + 1.5f);
            if (k >= 0)
            {
                netCogidas.Value |= 1 << k;
                var nombre = p.GetComponent<PlayerName>();
                int faltan = _mapa.Plano.llaves.Count - LlavesCogidas;
                AvisarClientRpc((nombre != null ? nombre.Name : "Un jugador") + " tiene una llave. " +
                    (faltan > 0 ? (faltan == 1 ? "Falta 1" : "Faltan " + faltan) : "¡Ya están todas: a la salida!"));
                return;
            }

            if (FaseActual != Fase.Llaves || Plana(p.transform.position, _mapa.PuntoSalida) > alcance + 3f) return;
            if (LlavesCogidas < _mapa.Plano.llaves.Count) return;

            float segundos = resistirPorNivel[Mathf.Clamp(Nivel, 1, resistirPorNivel.Length) - 1];
            netSeAbre.Value = NetworkManager.ServerTime.Time + segundos;
            netFase.Value = (int)Fase.Resistir;
            var horda = FindFirstObjectByType<HordeDirector>();
            if (horda != null) horda.Forzar(segundos);
            AvisarClientRpc("La salida se está abriendo: ¡aguantad!");
            return;
        }
    }

    [ClientRpc]
    private void AvisarClientRpc(string texto) => Notifications.Show(texto);

    // ---------- Lo que se ve ----------

    private void PonerVista()
    {
        var paleta = PaletaArcade.Cargar();
        for (int k = 0; k < _mapa.Plano.llaves.Count; k++)
        {
            var go = new GameObject("LlaveArcade_" + k);
            go.transform.SetParent(_mapa.transform, false);
            go.transform.position = _mapa.AEscena(_mapa.Plano.llaves[k]);
            if (paleta.llaves != null && paleta.llaves.Length > 0)
            {
                var m = Instantiate(paleta.llaves[k % paleta.llaves.Length], go.transform);
                m.name = "Modelo";
                Encajar(m, 0.55f);
            }
            var luz = new GameObject("Luz").AddComponent<Light>();
            luz.transform.SetParent(go.transform, false);
            luz.transform.localPosition = Vector3.up * 1.5f;
            luz.type = LightType.Point;
            luz.color = new Color(1f, 0.75f, 0.3f);
            luz.intensity = 5f;
            luz.range = 9f;
            _llavesVista.Add(go);
        }

        if (_mapa.Plano.alijo != null)
        {
            var go = new GameObject("Alijo");
            go.transform.SetParent(_mapa.transform, false);
            go.transform.position = _mapa.AEscena(_mapa.Plano.alijo.Value);
            if (paleta.alijo != null) Instantiate(paleta.alijo, go.transform).name = "Modelo";
            var luz = new GameObject("Luz").AddComponent<Light>();
            luz.transform.SetParent(go.transform, false);
            luz.transform.localPosition = Vector3.up * 1.8f;
            luz.type = LightType.Point;
            luz.color = new Color(0.35f, 0.65f, 1f);
            luz.intensity = 7f;
            luz.range = 11f;
        }

        _luzSalida = new GameObject("LuzSalida").AddComponent<Light>();
        _luzSalida.transform.SetParent(_mapa.transform, false);
        _luzSalida.transform.position = _mapa.PuntoSalida + Vector3.up * 3.6f;
        _luzSalida.type = LightType.Point;
        _luzSalida.range = 16f;
    }

    // El modelo, centrado en su sitio a 1,1 m del suelo y con ese tamano
    private static void Encajar(GameObject m, float tamano)
    {
        var rs = m.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return;
        Bounds b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        float s = tamano / Mathf.Max(0.001f, Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z)));
        Vector3 centro = m.transform.parent.position;
        m.transform.localScale *= s;
        m.transform.position = centro + Vector3.up * 1.1f - (b.center - m.transform.position) * s;
    }

    private void ActualizarVista()
    {
        for (int k = 0; k < _llavesVista.Count; k++)
        {
            var g = _llavesVista[k];
            if (g == null) continue;
            bool ver = (netCogidas.Value & (1 << k)) == 0;
            if (g.activeSelf != ver) g.SetActive(ver);
            if (ver) g.transform.rotation = Quaternion.Euler(0f, Time.time * 60f, 0f);
        }
        if (_luzSalida == null) return;
        bool todas = LlavesCogidas >= _llavesVista.Count;
        switch (FaseActual)
        {
            case Fase.Resistir:
                _luzSalida.color = new Color(1f, 0.55f, 0.1f);
                _luzSalida.intensity = Mathf.Repeat(Time.time, 0.8f) < 0.4f ? 12f : 2f;
                break;
            case Fase.Abierta:
                _luzSalida.color = new Color(0.3f, 1f, 0.45f);
                _luzSalida.intensity = 14f;
                break;
            default:
                _luzSalida.color = todas ? new Color(1f, 0.75f, 0.3f) : new Color(1f, 0.15f, 0.1f);
                _luzSalida.intensity = 7f;
                break;
        }
    }

    private const float Alto = 1080f;

    // Cartel mientras se construye el nivel; el objetivo lo pinta HUD
    void OnGUI()
    {
        if (!SinMapa || Event.current.type != EventType.Repaint) return;
        if (MatchManager.Instance != null && MatchManager.Instance.MatchOver) return;

        Matrix4x4 antes = GUI.matrix;
        float escala = Screen.height / Alto;
        GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(escala, escala, 1f));
        float ancho = Alto * ((float)Screen.width / Screen.height), y = Alto * 0.42f;
        EstiloHud.Relleno(new Rect(0f, 0f, ancho, Alto), Color.black);
        EstiloHud.Etiqueta(new Rect(0f, y, ancho, 100f), "NIVEL " + Nivel, EstiloHud.Gui(88, TextAnchor.MiddleCenter), EstiloHud.Texto);
        // Una luz roja que va y viene: se ve que sigue trabajando
        EstiloHud.Relleno(new Rect(ancho / 2f - 120f, y + 118f, 240f, 2f), EstiloMenu.Linea);
        EstiloHud.Relleno(new Rect(ancho / 2f - 120f + 180f * (0.5f - 0.5f * Mathf.Cos(Time.unscaledTime * 3f)), y + 118f, 60f, 2f), EstiloHud.Rojo);
        EstiloHud.Etiqueta(new Rect(0f, y + 134f, ancho, 30f), "Preparando el mapa", EstiloHud.Gui(20, TextAnchor.MiddleCenter, false), EstiloHud.Suave);
        GUI.matrix = antes;
    }

    public ObjetivoHud ParaHud()
    {
        var o = new ObjetivoHud { titulo = "NIVEL " + Nivel, metros = -1, cuenta = -1f };
        if (!MapaListo) return o;
        int total = _mapa.Plano.llaves.Count;
        switch (FaseActual)
        {
            case Fase.Resistir:
                o.texto = "Aguantad hasta que se abra la salida";
                o.cuentaTitulo = "SE ABRE EN";
                o.cuenta = SegundosParaAbrir;
                break;
            case Fase.Abierta: o.texto = "Salid todos juntos"; o.metros = Metros(); break;
            default:
                if (LlavesCogidas < total) o.texto = "Encuentra las llaves  <color=#C9A36B>" + LlavesCogidas + " / " + total + "</color>";
                else { o.texto = "Abre la salida"; o.metros = Metros(); }
                break;
        }

        int cerca = Cerca();
        if (cerca == 1) o.accion = "Coger la llave";
        else if (cerca == 2)
        {
            o.bloqueada = LlavesCogidas < total;
            o.accion = o.bloqueada ? "Cerrada: faltan llaves" : "Abrir la salida";
        }
        return o;
    }

    private int Metros()
    {
        var yo = NetworkPlayer.LocalPlayer;
        return yo == null ? 0 : Mathf.RoundToInt(Plana(yo.transform.position, _mapa.PuntoSalida));
    }

    private static float Plana(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x, dz = a.z - b.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    // ---------- Cambio de anfitrion ----------

    public void Guardar(WorldState.MatchState estado)
    {
        estado.mapaArcade = MapaActual;
        estado.faseArcade = netFase.Value;
        estado.llavesArcade = netCogidas.Value;
        estado.botinArcade = netBotin.Value;
        estado.faltaParaAbrir = SegundosParaAbrir;
    }

    // Solo si a esta maquina no le dio tiempo a ver la partida (acababa de entrar)
    public void Restaurar(WorldState.MatchState estado)
    {
        if (!IsServer || !Activo || estado.mapaArcade == 0) return;
        netSemilla.Value = (int)(estado.mapaArcade >> 8);
        netNivel.Value = Mathf.Clamp((int)(estado.mapaArcade & 0xFF), 1, Niveles);
        netFase.Value = estado.faseArcade;
        netCogidas.Value = estado.llavesArcade;
        netBotin.Value = estado.botinArcade;
        netSeAbre.Value = NetworkManager.ServerTime.Time + estado.faltaParaAbrir;
    }

    private static int Bits(int v)
    {
        int n = 0;
        while (v != 0) { v &= v - 1; n++; }
        return n;
    }
}
