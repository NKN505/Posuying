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

    private readonly NetworkVariable<bool> netActivo = new NetworkVariable<bool>();
    private readonly NetworkVariable<int> netSemilla = new NetworkVariable<int>();
    private readonly NetworkVariable<int> netNivel = new NetworkVariable<int>(1);
    private readonly NetworkVariable<int> netFase = new NetworkVariable<int>();
    private readonly NetworkVariable<int> netCogidas = new NetworkVariable<int>();     // un bit por llave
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

    private MapaArcade _mapa;
    private long _mapaDe = -1;
    private bool _construyendo, _colocado, _todosListos;
    private float _esperandoDesde, _sinTodos;
    private Vector3? _quieto;
    private readonly HashSet<ulong> _listos = new HashSet<ulong>();
    private long _listosDe = -1;
    private readonly List<GameObject> _llavesVista = new List<GameObject>();
    private Light _luzSalida;

    // Lo ultimo que ha visto esta maquina, por si le toca ser el nuevo anfitrion
    private struct Recuerdo { public bool activo; public int semilla, nivel, fase, cogidas; public float faltan; }
    private static Recuerdo _recuerdo;

    void Awake() => Instance = this;

    // ---------- Red ----------

    public override void OnNetworkSpawn()
    {
        if (IsServer)
        {
            var sesion = FindFirstObjectByType<OnlineSession>();
            if (sesion != null && sesion.IsMigrating)
            {
                var r = _recuerdo;
                netActivo.Value = r.activo;
                netSemilla.Value = r.semilla;
                netNivel.Value = Mathf.Max(1, r.nivel);
                netFase.Value = r.fase;
                netCogidas.Value = r.cogidas;
                netSeAbre.Value = NetworkManager.ServerTime.Time + r.faltan;
            }
            else
            {
                netActivo.Value = Elegido;
                netNivel.Value = 1;
                netFase.Value = 0;
                netCogidas.Value = 0;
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
        _recuerdo = new Recuerdo
        {
            activo = true, semilla = netSemilla.Value, nivel = netNivel.Value, fase = netFase.Value,
            cogidas = netCogidas.Value, faltan = SegundosParaAbrir
        };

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
        Transform sp = SpawnManager.Instance != null ? SpawnManager.Instance.GetSpawnPoint() : null;
        if (sp == null) return;
        // Cada uno en un hueco distinto alrededor del punto
        Vector3 hueco = Quaternion.Euler(0f, yo.OwnerClientId * 90f, 0f) * Vector3.forward * 0.9f;
        yo.TeleportarA(sp.position + hueco, sp.eulerAngles.y);
        _colocado = true;
        Fundido.DesdeNegro(0.8f);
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
            if (FinDelJuego.Instance != null) FinDelJuego.Instance.CompletarJuego();
            enabled = false;
            return;
        }
        PasarA(netNivel.Value + 1);
    }

    private void PasarA(int nivel)
    {
        LimpiarMapa();
        _todosListos = false;
        netFase.Value = 0;
        netCogidas.Value = 0;
        netSemilla.Value = SemillaNueva();
        netNivel.Value = nivel;

        // Los caidos vuelven al empezar un nivel
        foreach (var p in NetworkPlayer.AllPlayers)
        {
            if (p == null) continue;
            var estado = p.GetComponent<PlayerDownedState>();
            if (estado != null && !estado.CanAct) estado.ResetForNewMatch();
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
    private GUIStyle _estilo;

    void OnGUI()
    {
        if (!Activo || Event.current.type != EventType.Repaint) return;
        if (MatchManager.Instance != null && MatchManager.Instance.MatchOver) return;

        Matrix4x4 antes = GUI.matrix;
        float escala = Screen.height / Alto;
        GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(escala, escala, 1f));
        float ancho = Alto * ((float)Screen.width / Screen.height);
        if (_estilo == null) _estilo = new GUIStyle(GUI.skin.label) { richText = true, alignment = TextAnchor.MiddleCenter };

        if (SalaEspera.EnJuego)
        {
            if (!MapaListo || !_colocado)
            {
                Color c = GUI.color;
                GUI.color = Color.black;
                GUI.DrawTexture(new Rect(0f, 0f, ancho, Alto), Texture2D.whiteTexture);
                GUI.color = c;
                Texto(new Rect(0f, Alto * 0.45f, ancho, 60f), "NIVEL " + Nivel, 44);
                Texto(new Rect(0f, Alto * 0.45f + 56f, ancho, 40f), "Preparando el mapa...", 22);
            }
            else Objetivo(ancho);
        }
        GUI.matrix = antes;
    }

    private void Objetivo(float ancho)
    {
        int total = _mapa.Plano.llaves.Count;
        string t;
        switch (FaseActual)
        {
            case Fase.Resistir: t = "AGUANTAD: la salida se abre en " + Mathf.CeilToInt(SegundosParaAbrir) + " s"; break;
            case Fase.Abierta: t = "OBJETIVO: salid todos juntos (" + Metros() + " m)"; break;
            default:
                t = LlavesCogidas < total ? "NIVEL " + Nivel + "  ·  LLAVES " + LlavesCogidas + " / " + total
                                          : "OBJETIVO: abre la salida (" + Metros() + " m)";
                break;
        }
        Texto(new Rect(ancho / 2f - 400f, 38f, 800f, 24f), "<color=#ffe08a>" + t + "</color>", 18);

        if (UIState.BlocksGameplay) return;
        int cerca = Cerca();
        if (cerca == 0) return;
        string tecla = "Pulsa <b>" + Controles.Nombre(Accion.Interactuar) + "</b> para ";
        t = cerca == 1 ? tecla + "coger la llave"
          : LlavesCogidas >= total ? tecla + "abrir la salida" : "Cerrada: faltan llaves";
        Texto(new Rect(ancho / 2f - 400f, Alto * 0.62f, 800f, 40f), t, 26);
    }

    private int Metros()
    {
        var yo = NetworkPlayer.LocalPlayer;
        return yo == null ? 0 : Mathf.RoundToInt(Plana(yo.transform.position, _mapa.PuntoSalida));
    }

    private void Texto(Rect zona, string texto, int tamano)
    {
        _estilo.fontSize = tamano;
        Color antes = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.85f);
        GUI.Label(new Rect(zona.x + 2f, zona.y + 2f, zona.width, zona.height),
                  System.Text.RegularExpressions.Regex.Replace(texto, "</?color[^>]*>", ""), _estilo);
        GUI.color = antes;
        GUI.Label(zona, texto, _estilo);
    }

    private static float Plana(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x, dz = a.z - b.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    private static int Bits(int v)
    {
        int n = 0;
        while (v != 0) { v &= v - 1; n++; }
        return n;
    }
}
