using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;

/// <summary>La votacion en marcha, tal y como viaja a todos.</summary>
public struct VotacionTwitch : INetworkSerializeByMemcpy, IEquatable<VotacionTwitch>
{
    public int numero;                   // 0 = no hay; cambia en cada votacion
    public EventoTwitch a, b, c;
    public EventoTwitch gana;            // Ninguno mientras se vota
    public int va, vb, vc;
    public double acaba;                 // reloj de la partida

    public EventoTwitch Opcion(int i) => i == 0 ? a : i == 1 ? b : c;
    public int Votos(int i) => i == 0 ? va : i == 1 ? vb : vc;
    public int Total => va + vb + vc;

    public bool Equals(VotacionTwitch o) => numero == o.numero && a == o.a && b == o.b && c == o.c && gana == o.gana &&
                                            va == o.va && vb == o.vb && vc == o.vc && acaba == o.acaba;
}

/// <summary>Algo del chat que dura un rato.</summary>
public struct EfectoTwitch : INetworkSerializeByMemcpy, IEquatable<EfectoTwitch>
{
    public EventoTwitch tipo;
    public float dura;
    public double hasta;                 // reloj de la partida
    public bool Equals(EfectoTwitch o) => tipo == o.tipo && dura == o.dura && hasta == o.hasta;
}

// El chat de Twitch dentro de la partida: vota lo que pasa, da ordenes y presta su nombre
// a los zombis. Lo enciende el anfitrion en la sala de espera, con el tono que quiera.
//
// El chat lo lee SOLO el anfitrion (ChatTwitch) y todo lo decide el; los demas ven la
// votacion y los efectos por la red. Da igual que el que retransmita sea un invitado: basta
// con el nombre de su canal. Si se va el anfitrion, el nuevo se conecta al mismo canal y
// sigue (la votacion a medias se pierde; los efectos continuan).
//
// Los eventos estan en EventosTwitch; lo que hace cada uno, en Aplicar.
// Va en el mismo objeto que MatchManager (tiene NetworkObject).
public class ModoTwitch : NetworkBehaviour
{
    public static ModoTwitch Instance { get; private set; }

    [Header("Ritmo, por tono: suave, normal y cruel")]
    [Tooltip("Segundos entre una votacion y la siguiente")]
    public float[] pausaPorTono = { 90f, 70f, 45f };
    [Tooltip("Segundos entre dos ordenes cualesquiera")]
    public float[] entreOrdenes = { 20f, 15f, 8f };
    [Tooltip("Segundos hasta que se puede repetir la misma orden, y hasta que la misma persona puede dar otra")]
    public float[] repetirOrden = { 120f, 90f, 60f };

    [Header("Votaciones")]
    public float primeraVotacion = 30f;
    public float segundosVotacion = 35f;
    public float segundosResultado = 6f;

    [Header("Zombis con nombre")]
    [Tooltip("Zombis con nombre a la vez, como mucho")]
    public int maxConNombre = 10;
    [Tooltip("Quien no escribe nada en este tiempo deja de salir, en segundos")]
    public float olvidar = 600f;

    // ---------- Estado compartido ----------

    private readonly NetworkVariable<bool> netActivo = new NetworkVariable<bool>();
    private readonly NetworkVariable<FixedString32Bytes> netCanal = new NetworkVariable<FixedString32Bytes>();
    private readonly NetworkVariable<byte> netTono = new NetworkVariable<byte>();
    private readonly NetworkVariable<byte> netPuede = new NetworkVariable<byte>();      // bits: Votos, Nombres, Ordenes
    private readonly NetworkVariable<byte> netEstado = new NetworkVariable<byte>();
    private readonly NetworkVariable<bool> netParado = new NetworkVariable<bool>();     // !parar
    private readonly NetworkVariable<VotacionTwitch> netVoto = new NetworkVariable<VotacionTwitch>();
    private readonly NetworkList<EfectoTwitch> netEfectos = new NetworkList<EfectoTwitch>();

    public const byte Votos = 1, Nombres = 2, Ordenes = 4;

    /// <summary>El chat participa en esta partida.</summary>
    public static bool Activo => Instance != null && Instance.IsSpawned && Instance.netActivo.Value;

    /// <summary>El codigo de la partida tal y como se puede ensenar: tapado si se esta retransmitiendo.</summary>
    public static string Tapar(string codigo) => Activo ? "* * * * * *" : codigo;

    public string Canal => netCanal.Value.ToString();
    public TonoTwitch Tono => (TonoTwitch)netTono.Value;
    public byte Puede => netPuede.Value;
    public EstadoTwitch Estado => (EstadoTwitch)netEstado.Value;
    public bool Parado => netParado.Value;
    public VotacionTwitch Voto => netVoto.Value;
    public float SegundosDeVoto => Mathf.Max(0f, (float)(netVoto.Value.acaba - NetworkManager.ServerTime.Time));
    public NetworkList<EfectoTwitch> Efectos => netEfectos;

    // Encendido desde que se abrio el juego: el canal se recuerda siempre, pero cada dia lo
    // enciende el anfitrion. Asi nadie se mete sin querer en una partida que no se emite.
    private static bool _encendido;

    void Awake()
    {
        Instance = this;
        gameObject.AddComponent<PanelTwitch>();
    }

    public override void OnNetworkSpawn()
    {
        if (!IsServer) return;
        ChatTwitch.Llega += AlHablar;
        ChatTwitch.Expulsado += AlExpulsar;
        Olvidar();
        netVoto.Value = default;
        netEfectos.Clear();

        if (OnlineSession.SigueLaPartida)
        {
            // Seguimos nosotros. El reloj de la red es otro: los efectos, con lo que les quedaba
            foreach (var r in _restan) Encender(r.Key, r.Value.x, r.Value.y);
        }
        else
        {
            _restan.Clear();
            netParado.Value = false;
            netEstado.Value = 0;
            netCanal.Value = ChatTwitch.Limpiar(GameSettings.TwitchCanal);
            netTono.Value = (byte)GameSettings.TwitchTono;
            netPuede.Value = (byte)GameSettings.TwitchPuede;
            // De otra partida de la que solo tenemos la foto: lo dira Restaurar
            netActivo.Value = _encendido && !OnlineSession.EsRelevo && !netCanal.Value.IsEmpty;
        }
    }

    public override void OnNetworkDespawn()
    {
        ChatTwitch.Llega -= AlHablar;
        ChatTwitch.Expulsado -= AlExpulsar;
        ChatTwitch.Desconectar();
        Olvidar();
    }

    // Lo de quien habla y las esperas: solo le sirve a este anfitrion
    private void Olvidar()
    {
        _votos.Clear();
        _gente.Clear();
        _piden.Clear();
        _vivos.Clear();
        _expulsados.Clear();
        _ordenDe.Clear();
        _ordenUsada.Clear();
        _votoDesde = _resultadoHasta = -1f;
        _jugando = false;
        _ordenLibre = 0f;
    }

    // ---------- Lo que elige el anfitrion en la sala ----------

    public void Encender(bool si, string canal)
    {
        if (!IsServer) return;
        canal = ChatTwitch.Limpiar(canal);
        _encendido = si && canal.Length > 0;
        if (canal.Length > 0) { GameSettings.TwitchCanal = canal; GameSettings.GuardarTwitch(); }
        netCanal.Value = canal;
        netActivo.Value = _encendido;
        netParado.Value = false;
        if (!_encendido) { ChatTwitch.Desconectar(); netEstado.Value = 0; Reiniciar(); }
    }

    public void PonerTono(TonoTwitch tono)
    {
        if (!IsServer) return;
        netTono.Value = (byte)tono;
        GameSettings.TwitchTono = (int)tono;
        GameSettings.GuardarTwitch();
    }

    public void PonerPuede(byte que, bool si)
    {
        if (!IsServer) return;
        netPuede.Value = (byte)(si ? netPuede.Value | que : netPuede.Value & ~que);
        GameSettings.TwitchPuede = netPuede.Value;
        GameSettings.GuardarTwitch();
    }

    private bool Deja(byte que) => (netPuede.Value & que) != 0;

    /// <summary>Partida nueva con la misma gente: nada a medias (lo llama MatchManager).</summary>
    public void Reiniciar()
    {
        if (!IsServer) return;
        netVoto.Value = default;
        netEfectos.Clear();
        _restan.Clear();
        _votos.Clear();
        _vivos.Clear();
        _jugando = false;
        _votoDesde = _resultadoHasta = -1f;
    }

    // ---------- Cada fotograma ----------

    // Lo que le queda a cada efecto (x) y lo que dura (y), en todas las maquinas: por si a
    // esta le toca seguir de anfitrion
    private readonly Dictionary<EventoTwitch, Vector2> _restan = new Dictionary<EventoTwitch, Vector2>();

    private bool _jugando;
    private float _proximaVotacion, _votoDesde, _resultadoHasta, _proximoRecuento;

    private bool SePuedeJugar => SalaEspera.EnJuego && !ModoArcade.Preparando && !ModoArcade.SinMapa &&
                                 MatchManager.Instance != null && !MatchManager.Instance.MatchOver && AlguienEnPie();

    void Update()
    {
        if (!IsSpawned) return;

        _restan.Clear();
        double reloj = NetworkManager.ServerTime.Time;
        for (int i = 0; i < netEfectos.Count; i++)
        {
            float queda = (float)(netEfectos[i].hasta - reloj);
            if (queda > 0f) _restan[netEfectos[i].tipo] = new Vector2(queda, netEfectos[i].dura);
        }

        if (!IsServer) return;
        for (int i = netEfectos.Count - 1; i >= 0; i--) if (netEfectos[i].hasta <= reloj) netEfectos.RemoveAt(i);

        if (netActivo.Value) ChatTwitch.Conectar(Canal); else ChatTwitch.Desconectar();
        byte estado = (byte)ChatTwitch.Estado;
        if (netEstado.Value != estado) netEstado.Value = estado;

        Votacion();
    }

    private static bool AlguienEnPie()
    {
        foreach (var p in NetworkPlayer.AllPlayers) if (EnPie(p)) return true;
        return false;
    }

    private static bool EnPie(PlayerController p)
    {
        if (p == null || p.GetComponent<NetworkPlayer>() == null) return false;
        var estado = p.GetComponent<PlayerDownedState>();
        return estado == null || estado.CanAct;
    }

    // ---------- Votaciones ----------

    private readonly Dictionary<string, int> _votos = new Dictionary<string, int>();
    private EventoTwitch _ultimoGanador;

    private void Votacion()
    {
        var v = netVoto.Value;
        float ahora = Time.time;

        // Se ha apagado, parado o acabado la partida: lo que hubiera a medias se quita
        if (!netActivo.Value || netParado.Value || !Deja(Votos) || !SalaEspera.EnJuego ||
            (MatchManager.Instance != null && MatchManager.Instance.MatchOver))
        {
            if (v.numero != 0) netVoto.Value = default;
            _jugando = false;
            return;
        }
        if (!_jugando) { _jugando = true; _proximaVotacion = ahora + primeraVotacion; }

        if (v.numero == 0)
        {
            // Sin conexion no se pregunta: decidiria siempre el azar
            if (ahora >= _proximaVotacion && Estado == EstadoTwitch.Conectado && SePuedeJugar) Preguntar();
            return;
        }

        if (v.gana == EventoTwitch.Ninguno)
        {
            if (ahora >= _proximoRecuento) { _proximoRecuento = ahora + 0.4f; Contar(ref v); netVoto.Value = v; }
            if (NetworkManager.ServerTime.Time >= v.acaba) Cerrar(v);
        }
        else if (ahora >= _resultadoHasta)
        {
            netVoto.Value = default;
            _proximaVotacion = ahora + pausaPorTono[(int)Tono];
        }
    }

    private int _numero;

    private void Preguntar()
    {
        var posibles = new List<EventosTwitch.Ficha>();
        foreach (var f in EventosTwitch.Todos) if (EventosTwitch.Vale(f, Tono) && SePuede(f.tipo)) posibles.Add(f);
        var salen = EventosTwitch.Elegir(Tono, posibles, _ultimoGanador);
        if (salen.Count < 3) { _proximaVotacion = Time.time + 5f; return; }
        Abrir(salen[0], salen[1], salen[2]);
    }

    /// <summary>Empieza una votacion con esas tres opciones. Solo servidor.</summary>
    public void Abrir(EventoTwitch a, EventoTwitch b, EventoTwitch c)
    {
        _votos.Clear();
        netVoto.Value = new VotacionTwitch
        {
            numero = ++_numero, a = a, b = b, c = c, acaba = NetworkManager.ServerTime.Time + segundosVotacion
        };
    }

    private void Contar(ref VotacionTwitch v)
    {
        v.va = v.vb = v.vc = 0;
        foreach (int voto in _votos.Values)
            if (voto == 1) v.va++; else if (voto == 2) v.vb++; else v.vc++;
    }

    private void Cerrar(VotacionTwitch v)
    {
        Contar(ref v);
        // Gana la mas votada; con empate (o sin votos), al azar entre ellas
        int mejor = Mathf.Max(v.va, Mathf.Max(v.vb, v.vc)), cuantas = 0;
        for (int i = 0; i < 3; i++)
            if (v.Votos(i) == mejor && Random.Range(0, ++cuantas) == 0) v.gana = v.Opcion(i);

        // En estos segundos puede haber dejado de tener sentido (se han curado solos, ya hay horda)
        if (!SePuede(v.gana))
            for (int i = 0; i < 3; i++) if (SePuede(v.Opcion(i))) { v.gana = v.Opcion(i); break; }

        netVoto.Value = v;
        _ultimoGanador = v.gana;
        _resultadoHasta = Time.time + segundosResultado;

        // Si trae un enemigo especial, lleva el nombre de alguien que lo ha votado
        int elegida = v.a == v.gana ? 1 : v.b == v.gana ? 2 : 3;
        string alguien = "";
        int n = 0;
        foreach (var par in _votos)
            if (par.Value == elegida && Random.Range(0, ++n) == 0) alguien = _gente.TryGetValue(par.Key, out var g) ? g.nombre : par.Key;
        if (SePuedeJugar) Aplicar(v.gana, "", alguien);
    }

    // ---------- El chat habla ----------

    private class Persona { public string nombre; public float hablo; public float salio = -9999f; }

    private readonly Dictionary<string, Persona> _gente = new Dictionary<string, Persona>();
    private readonly List<string> _piden = new List<string>();              // quieren ser zombi, por orden
    private readonly HashSet<string> _expulsados = new HashSet<string>();
    private readonly Dictionary<string, float> _ordenDe = new Dictionary<string, float>();
    private readonly Dictionary<EventoTwitch, float> _ordenUsada = new Dictionary<EventoTwitch, float>();
    private float _ordenLibre;

    private void AlHablar(MensajeTwitch m)
    {
        if (!netActivo.Value || _expulsados.Contains(m.login)) return;

        string orden = EventosTwitch.Orden(m.texto);
        if (m.manda && (orden == "parar" || orden == "seguir"))
        {
            bool parar = orden == "parar";
            if (netParado.Value != parar)
            {
                netParado.Value = parar;
                AvisarClientRpc(parar ? "El chat queda en pausa (!seguir para volver)" : "El chat vuelve a jugar");
            }
            return;
        }

        if (!_gente.TryGetValue(m.login, out var quien))
        {
            if (_gente.Count >= 500) Podar();
            _gente[m.login] = quien = new Persona();
        }
        quien.nombre = m.nombre;
        quien.hablo = Time.time;
        if (netParado.Value) return;

        if (orden.Length > 0)
        {
            if (orden == "zombi") { if (Deja(Nombres)) Pedir(m.login); }
            else if (Deja(Ordenes)) Ordenar(EventosTwitch.DeOrden(orden), m.login, m.nombre);
            return;
        }

        int voto = netVoto.Value.numero != 0 && netVoto.Value.gana == EventoTwitch.Ninguno ? EventosTwitch.Voto(m.texto) : 0;
        if (voto == 0) return;
        _votos[m.login] = voto;    // uno por persona: vale el ultimo
        Pedir(m.login);            // y quien participa sale antes
    }

    private void Pedir(string login)
    {
        if (_piden.Count < 200 && !_piden.Contains(login)) _piden.Add(login);
    }

    private void Podar()
    {
        var fuera = new List<string>();
        foreach (var par in _gente) if (Time.time - par.Value.hablo > 120f) fuera.Add(par.Key);
        foreach (string s in fuera) _gente.Remove(s);
        if (_gente.Count >= 500) _gente.Clear();   // un canal enorme: se vuelve a llenar en segundos
    }

    private void Ordenar(EventosTwitch.Ficha f, string login, string nombre)
    {
        if (f == null || !EventosTwitch.Vale(f, Tono) || Time.time < _ordenLibre || !SePuedeJugar) return;
        float espera = repetirOrden[(int)Tono];
        if (_ordenDe.TryGetValue(login, out float suya) && Time.time < suya) return;
        if (_ordenUsada.TryGetValue(f.tipo, out float usada) && Time.time < usada) return;
        if (!SePuede(f.tipo)) return;

        _ordenLibre = Time.time + entreOrdenes[(int)Tono];
        if (_ordenDe.Count > 1000) _ordenDe.Clear();
        _ordenDe[login] = Time.time + espera;
        // En suave cuesta mas fastidiar; en cruel, ayudar
        bool alReves = Tono == TonoTwitch.Suave && !f.bueno || Tono == TonoTwitch.Cruel && f.bueno;
        _ordenUsada[f.tipo] = Time.time + espera * (alReves ? 2f : 1f);
        Aplicar(f.tipo, nombre, nombre);
    }

    // ---------- Que pasa ----------

    private static HordeDirector Horda => FindFirstObjectByType<HordeDirector>();

    /// <summary>Ahora mismo tiene sentido: no esta ya pasando, ni lo contrario.</summary>
    public bool SePuede(EventoTwitch tipo)
    {
        switch (tipo)
        {
            case EventoTwitch.Horda: { var h = Horda; return h != null && h.active && h.PuedeAdelantarse; }
            case EventoTwitch.Especial: { var d = FindFirstObjectByType<DirectorEspeciales>(); return d != null && d.activo; }
            case EventoTwitch.Apagon: return !Dura(EventoTwitch.Apagon);
            case EventoTwitch.Atasco: return !Dura(EventoTwitch.Atasco) && !Dura(EventoTwitch.Doble);
            case EventoTwitch.Doble: return !Dura(EventoTwitch.Doble) && !Dura(EventoTwitch.Atasco);
            case EventoTwitch.Niebla: case EventoTwitch.Claro: return !Dura(EventoTwitch.Niebla) && !Dura(EventoTwitch.Claro);
            case EventoTwitch.Rapidos: case EventoTwitch.Lentos: return !Dura(EventoTwitch.Rapidos) && !Dura(EventoTwitch.Lentos);
            case EventoTwitch.Vida: return MatchManager.Instance != null && MatchManager.Instance.Lives < MatchManager.Instance.coopLives;
            case EventoTwitch.Cura:
                foreach (var p in NetworkPlayer.AllPlayers) if (EnPie(p) && p.GetHealth() < p.GetMaxHealth() * 0.9f) return true;
                return false;
            default: return tipo != EventoTwitch.Ninguno;
        }
    }

    /// <summary>Hace que pase. 'quien' lo ha mandado (vacio = lo ha votado el chat). Solo servidor.</summary>
    public void Aplicar(EventoTwitch tipo, string quien, string nombreEspecial = "")
    {
        var f = EventosTwitch.De(tipo);
        if (!IsServer || f == null) return;
        var catalogo = CatalogoObjetosSoltados.Instance;

        if (f.segundos > 0f) Encender(tipo, f.segundos, f.segundos);
        else switch (tipo)
        {
            case EventoTwitch.Horda: { var h = Horda; if (h != null) h.Adelantar(); break; }
            case EventoTwitch.Especial:
                var especiales = FindFirstObjectByType<DirectorEspeciales>();
                if (especiales != null) especiales.TraerDelChat(Deja(Nombres) ? nombreEspecial : "");
                break;
            case EventoTwitch.Botiquines: if (catalogo != null) Regalar(catalogo.botiquin); break;
            case EventoTwitch.Municion: if (catalogo != null) { Regalar(catalogo.municion); Regalar(catalogo.cartuchos); } break;
            case EventoTwitch.Cura:
                foreach (var p in NetworkPlayer.AllPlayers) if (EnPie(p)) p.Heal(p.GetMaxHealth() * 0.5f);
                break;
            case EventoTwitch.Vida: MatchManager.Instance.RegalarVida(); break;
        }
        Debug.Log("[Twitch] " + tipo + (string.IsNullOrEmpty(quien) ? " (votado)" : " (orden)"));
        AvisarClientRpc((string.IsNullOrEmpty(quien) ? "El chat" : quien) + ": " + f.aviso);
    }

    private void Encender(EventoTwitch tipo, float queda, float dura)
    {
        for (int i = netEfectos.Count - 1; i >= 0; i--) if (netEfectos[i].tipo == tipo) netEfectos.RemoveAt(i);
        netEfectos.Add(new EfectoTwitch { tipo = tipo, dura = dura, hasta = NetworkManager.ServerTime.Time + queda });
    }

    // Una caja al lado de cada uno, en suelo firme
    private static void Regalar(ObjetoSoltado prefab)
    {
        foreach (var p in NetworkPlayer.AllPlayers)
        {
            if (!EnPie(p)) continue;
            Vector3 pies = p.transform.position, sitio = pies;
            for (int i = 0; i < 8; i++)
            {
                Vector3 c = pies + Quaternion.Euler(0f, Random.Range(-70f, 70f), 0f) * p.transform.forward * Random.Range(1.6f, 2.4f);
                if (!NavMesh.SamplePosition(c, out var hit, 1f, NavMesh.AllAreas) || Mathf.Abs(hit.position.y - pies.y) > 1.2f) continue;
                if (Physics.Linecast(pies + Vector3.up, hit.position + Vector3.up, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                sitio = hit.position;
                break;
            }
            CatalogoObjetosSoltados.Instance.Soltar(prefab, sitio);
        }
    }

    [ClientRpc]
    private void AvisarClientRpc(string texto) => Notifications.Show(texto);

    // ---------- Efectos: lo que pregunta el resto del juego ----------

    /// <summary>Ese efecto del chat esta en marcha.</summary>
    public static bool Dura(EventoTwitch tipo) => Instance != null && Instance.IsSpawned && Instance._restan.ContainsKey(tipo);

    /// <summary>Por cuanto se multiplica la distancia a la que se ve. Entra y sale despacio, igual en todos.</summary>
    public static float FactorBruma => Suave(EventoTwitch.Niebla, 0.5f) * Suave(EventoTwitch.Claro, 1.7f);
    public static float FactorVelocidad => Dura(EventoTwitch.Rapidos) ? 1.35f : Dura(EventoTwitch.Lentos) ? 0.6f : 1f;
    /// <summary>Por cuanto se multiplica el dano de los jugadores.</summary>
    public static float FactorDano => Dura(EventoTwitch.Doble) ? 2f : 1f;

    private static float Suave(EventoTwitch tipo, float valor)
    {
        if (!Dura(tipo)) return 1f;
        Vector2 r = Instance._restan[tipo];
        float k = Mathf.Clamp01(Mathf.Min(r.x, r.y - r.x) / 3f);
        return Mathf.Lerp(1f, valor, k * k * (3f - 2f * k));
    }

    // ---------- Zombis con nombre ----------

    private readonly Dictionary<string, EnemyBehaviour> _vivos = new Dictionary<string, EnemyBehaviour>();
    private readonly List<string> _sobran = new List<string>();

    /// <summary>Le pone a un enemigo recien creado el nombre de alguien del chat, si toca. Solo servidor.</summary>
    public static void Bautizar(EnemyBehaviour enemigo)
    {
        var yo = Instance;
        if (!Activo || !yo.IsServer || yo.netParado.Value || !yo.Deja(Nombres)) return;

        yo._sobran.Clear();
        foreach (var par in yo._vivos) if (par.Value == null || !par.Value.IsSpawned || par.Value.IsDead) yo._sobran.Add(par.Key);
        foreach (string s in yo._sobran) yo._vivos.Remove(s);
        if (yo._vivos.Count >= yo.maxConNombre) return;

        string login = yo.AQuienLeToca();
        if (login == null) return;
        var quien = yo._gente[login];
        quien.salio = Time.time;
        yo._vivos[login] = enemigo;
        enemigo.PonerNombre(quien.nombre);
    }

    /// <summary>Este enemigo ya trae el nombre de alguien (un especial pedido, o tras cambiar de anfitrion).
    /// Si ese nombre lo llevaba otro, se lo quita: nadie sale en dos a la vez. Solo servidor.</summary>
    public static void Anotar(EnemyBehaviour enemigo)
    {
        if (!Activo || !Instance.IsServer || enemigo.Nombre.Length == 0) return;
        string login = enemigo.Nombre.ToLowerInvariant();
        if (Instance._vivos.TryGetValue(login, out var otro) && otro != null && otro != enemigo) otro.PonerNombre("");
        Instance._vivos[login] = enemigo;
    }

    // Primero los que lo han pedido o han votado; si no, el que mas lleve sin salir
    private string AQuienLeToca()
    {
        for (int i = 0; i < _piden.Count; i++)
        {
            string l = _piden[i];
            if (_vivos.ContainsKey(l)) continue;
            _piden.RemoveAt(i--);
            if (_gente.ContainsKey(l)) return l;
        }
        string mejor = null;
        float antes = float.MaxValue;
        foreach (var par in _gente)
        {
            if (Time.time - par.Value.hablo > olvidar || par.Value.salio >= antes || _vivos.ContainsKey(par.Key)) continue;
            antes = par.Value.salio;
            mejor = par.Key;
        }
        return mejor;
    }

    // Un moderador lo ha echado del chat: fuera tambien de aqui
    private void AlExpulsar(string login)
    {
        _expulsados.Add(login);
        _gente.Remove(login);
        _piden.Remove(login);
        _votos.Remove(login);
        _vivos.Remove(login);
        foreach (var e in EnemyBehaviour.All)
            if (e != null && string.Equals(e.Nombre, login, StringComparison.OrdinalIgnoreCase)) e.PonerNombre("");
    }

    /// <summary>Un zombi con nombre ha tumbado a un jugador: su minuto de gloria. Solo servidor.</summary>
    public static void HaTumbado(string nombre, Component victima)
    {
        if (!Activo || !Instance.IsServer || string.IsNullOrEmpty(nombre)) return;
        var n = victima.GetComponent<PlayerName>();
        if (n != null) Instance.AvisarClientRpc("¡El zombi de " + nombre + " ha tumbado a " + n.Name + "!");
    }

    // ---------- Cambio de anfitrion ----------

    public void Guardar(WorldState.MatchState estado)
    {
        estado.twitchCanal = netActivo.Value ? Canal : "";
        estado.twitchTono = netTono.Value;
        estado.twitchPuede = netPuede.Value;
    }

    // Solo si a esta maquina no le dio tiempo a ver la partida (acababa de entrar)
    public void Restaurar(WorldState.MatchState estado)
    {
        if (!IsServer || string.IsNullOrEmpty(estado.twitchCanal)) return;
        netCanal.Value = estado.twitchCanal;
        netTono.Value = estado.twitchTono;
        netPuede.Value = estado.twitchPuede;
        netActivo.Value = true;
    }
}
