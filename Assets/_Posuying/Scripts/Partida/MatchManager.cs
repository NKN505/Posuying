using Unity.Netcode;
using UnityEngine;

// Lleva las vidas compartidas del equipo y decide cuando se acaba la partida.
// Es autoridad del servidor, como la vida de los personajes.
//
// Se pone en un objeto de la escena que tenga NetworkObject.
public class MatchManager : NetworkBehaviour
{
    public static MatchManager Instance { get; private set; }

    [Header("Vidas compartidas")]
    [Tooltip("Vidas del equipo cuando hay mas de un jugador")]
    public int coopLives = 5;
    [Tooltip("Vidas jugando solo. Por diseno son las mismas que en cooperativo: 5 para toda la partida")]
    public int soloLives = 5;

    private readonly NetworkVariable<int> netLives = new NetworkVariable<int>(
        0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    private readonly NetworkVariable<bool> netMatchOver = new NetworkVariable<bool>(
        false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    public int Lives => netLives.Value;
    public bool MatchOver => netMatchOver.Value;

    // Como ha acabado: solo cuenta con MatchOver. En Historia la victoria va a la
    // escena del final; en Arcade se queda en la partida, para poder jugar otra vez.
    private readonly NetworkVariable<bool> netVictoria = new NetworkVariable<bool>();

    /// <summary>La partida ha terminado bien y se estan viendo los resultados.</summary>
    public static bool Victoria => Instance != null && Instance.IsSpawned && Instance.netMatchOver.Value && Instance.netVictoria.Value;

    // En que momento del ritmo de hordas esta la partida (lo decide HordeDirector en
    // el servidor). Viaja para que el aviso y la musica lleguen a todos a la vez.
    private readonly NetworkVariable<FaseHorda> netFaseHorda = new NetworkVariable<FaseHorda>(
        FaseHorda.Calma, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    public FaseHorda FaseHorda => netFaseHorda.Value;

    public void PonerFaseHorda(FaseHorda fase)
    {
        if (IsServer && IsSpawned && netFaseHorda.Value != fase) netFaseHorda.Value = fase;
    }

    private const string SonidoHorda = "Play_Horda_Aviso";   // un aullido y la manada que responde

    public override void OnNetworkSpawn()
    {
        if (IsServer)
        {
            // El objeto guarda lo de la partida anterior: en una nueva, todo a cero. Antes se
            // empezaba con las vidas que quedaban, o directamente en la pantalla de derrota.
            bool sigue = OnlineSession.SigueLaPartida;
            _livesReady = _startedAsCoop = sigue;
            if (!sigue)
            {
                netLives.Value = 0;            // las pone Update en cuanto hay alguien jugando
                netMatchOver.Value = false;
                netVictoria.Value = false;
            }
            netFaseHorda.Value = FaseHorda.Calma;
        }
        if (!OnlineSession.EsRelevo && WorldRestorer.Instance != null) WorldRestorer.Instance.Olvidar();
        netFaseHorda.OnValueChanged += AlCambiarFaseHorda;
        SonidoSuelto.Preparar(SonidoHorda);
    }

    public override void OnNetworkDespawn() => netFaseHorda.OnValueChanged -= AlCambiarFaseHorda;

    private void AlCambiarFaseHorda(FaseHorda antes, FaseHorda ahora)
    {
        if (ahora != FaseHorda.Aviso) return;
        Notifications.Show("¡Se acerca una horda!");
        // Sin posicion (2D): se oye igual este donde este cada uno
        SonidoSuelto.Sonar(SonidoHorda, Vector3.zero, null, 8f);
    }

    // La foto de la partida, para que cualquiera pueda seguirla si se va el anfitrion.
    // Va por aqui porque WorldRestorer no es un objeto de red.
    public void MandarFoto(byte[] foto) { if (IsServer && IsSpawned) FotoClientRpc(foto); }

    [ClientRpc]
    private void FotoClientRpc(byte[] foto)
    {
        if (!IsServer && WorldRestorer.Instance != null) WorldRestorer.Instance.GuardarCopia(foto);
    }

    private bool _livesReady;
    private bool _startedAsCoop;

    void Awake()
    {
        Instance = this;
    }

    void Update()
    {
        if (!IsServer) return;

        // Las vidas se fijan cuando ya hay alguien jugando: antes no sabemos
        // si la partida es en solitario o acompanada.
        if (NetworkPlayer.AllPlayers.Count == 0) return;

        bool isCoop = NetworkManager.ConnectedClientsIds.Count > 1;

        if (!_livesReady)
        {
            netLives.Value = isCoop ? coopLives : soloLives;
            _startedAsCoop = isCoop;
            _livesReady = true;
            return;
        }

        // Si empezaste solo y luego entra alguien, el equipo gana las vidas de
        // diferencia. No se reponen las ya gastadas ni se pasa del tope de coop,
        // asi que entrar y salir no sirve para farmear vidas.
        if (isCoop && !_startedAsCoop)
        {
            _startedAsCoop = true;

            int bonus = Mathf.Max(0, coopLives - soloLives);
            int before = netLives.Value;
            netLives.Value = Mathf.Min(coopLives, before + bonus);

            if (netLives.Value > before)
                AnnounceBonusClientRpc(netLives.Value - before, netLives.Value);
        }
    }

    [ClientRpc]
    private void AnnounceBonusClientRpc(int gained, int total)
    {
        Notifications.Show("Ha entrado un compañero: +" + gained +
                           " vidas de equipo (ahora " + total + ")");
    }

    // Tras un cambio de anfitrion: las vidas que quedaban, no las del principio
    public void RestaurarVidas(int vidas)
    {
        if (!IsServer) return;
        netLives.Value = Mathf.Max(0, vidas);
        _startedAsCoop = NetworkManager.ConnectedClientsIds.Count > 1;
        _livesReady = true;   // que Update no las vuelva a poner al valor inicial
    }

    // Gasta una vida. Devuelve false si ya no quedaba ninguna.
    public bool TryConsumeLife()
    {
        if (!IsServer) return false;
        if (netLives.Value <= 0) return false;

        netLives.Value--;
        AnnounceLivesClientRpc(netLives.Value);
        return true;
    }

    [ClientRpc]
    private void AnnounceLivesClientRpc(int remaining)
    {
        Notifications.Show(remaining > 0
            ? "Quedan " + remaining + " vida(s) de equipo"
            : "Última vida gastada: no quedan más");
    }

    /// <summary>Una vida mas para el equipo, sin pasar del tope (la regala el chat de Twitch).</summary>
    public void RegalarVida()
    {
        if (IsServer && !netMatchOver.Value) netLives.Value = Mathf.Min(coopLives, netLives.Value + 1);
    }

    // Se llama cada vez que alguien queda eliminado
    public void CheckDefeat()
    {
        if (!IsServer || netMatchOver.Value) return;

        var players = NetworkPlayer.AllPlayers;
        if (players.Count == 0) return;

        foreach (var player in players)
        {
            if (player == null) continue;

            var state = player.GetComponent<PlayerDownedState>();
            if (state == null) continue;

            // Si queda alguien en pie o abatido (todavia recuperable), seguimos
            if (!state.IsOut) return;
        }

        netMatchOver.Value = true;
        if (EstadisticasPartida.Instance != null) EstadisticasPartida.Instance.Publicar(false, "Habéis caído todos");

        // Por RPC: antes el aviso solo salia en la pantalla del anfitrion
        AnnounceDefeatClientRpc();
    }

    // Derrota por algo que no es quedarse sin jugadores (la bomba ha explotado)
    public void DeclararDerrota()
    {
        if (!IsServer || netMatchOver.Value) return;
        netMatchOver.Value = true;
        if (EstadisticasPartida.Instance != null) EstadisticasPartida.Instance.Publicar(false, "La bomba ha explotado");
    }

    /// <summary>Han ganado, sin salir de la partida (Arcade). Solo servidor.</summary>
    public void DeclararVictoria(string motivo)
    {
        if (!IsServer || netMatchOver.Value) return;
        netVictoria.Value = true;
        netMatchOver.Value = true;
        if (EstadisticasPartida.Instance != null) EstadisticasPartida.Instance.Publicar(true, motivo);
    }

    [ClientRpc]
    private void AnnounceDefeatClientRpc()
    {
        Notifications.Show("Habéis caído todos");
    }

    // ---------- Reiniciar ----------

    [ServerRpc(RequireOwnership = false)]
    public void RestartMatchServerRpc()
    {
        if (!IsServer) return;

        bool isCoop = NetworkManager.ConnectedClientsIds.Count > 1;

        netLives.Value = isCoop ? coopLives : soloLives;
        _startedAsCoop = isCoop;
        netMatchOver.Value = false;
        netVictoria.Value = false;

        // Se vuelve a empezar desde el 1er tercio. ANTES de reaparecer a nadie:
        // el cliente elige su punto con este valor, y si le llegara despues
        // reapareceria en el tercio de la partida anterior.
        if (ProgresoTercios.Instance != null) ProgresoTercios.Instance.Reiniciar();
        if (MisionBomba.Instance != null) MisionBomba.Instance.Reiniciar();
        if (ModoArcade.Instance != null) ModoArcade.Instance.Reiniciar();
        if (ModoTwitch.Instance != null) ModoTwitch.Instance.Reiniciar();
        if (EstadisticasPartida.Instance != null) EstadisticasPartida.Instance.Reiniciar();

        // Todos vuelven a estar en pie y en su punto de aparicion
        foreach (var player in NetworkPlayer.AllPlayers)
        {
            if (player == null) continue;

            var state = player.GetComponent<PlayerDownedState>();
            if (state != null) state.ResetForNewMatch();

            // Y sin nada de la partida anterior: solo el equipo de salida
            var inventario = player.GetComponent<Inventory>();
            if (inventario != null) { inventario.Vaciar(); inventario.DarEquipoInicial(); }
        }

        // Las llaves, tarjetas y armas del mapa vuelven a su sitio
        foreach (var recogible in FindObjectsByType<ItemPickup>(FindObjectsSortMode.None)) recogible.Reponer();
        Key.ReponerTodas();
        Tarjeta.ReponerTodas();

        // Vaciar el mapa de enemigos: el director volvera a llenarlo
        foreach (var enemy in FindObjectsByType<EnemyBehaviour>(FindObjectsSortMode.None))
        {
            if (enemy != null && enemy.NetworkObject != null && enemy.NetworkObject.IsSpawned)
                Destroy(enemy.gameObject);
        }

        // Y el ritmo de cero. En Arcade ya lo hace el cambio de nivel.
        if (!ModoArcade.Activo)
        {
            var horda = FindFirstObjectByType<HordeDirector>();
            if (horda != null) horda.Reiniciar();
            var especiales = FindFirstObjectByType<DirectorEspeciales>();
            if (especiales != null) especiales.Reiniciar();
            PonerFaseHorda(FaseHorda.Calma);
        }

        // Y de lo que quedo tirado (municion, botiquines, mochilas de la partida anterior)
        foreach (var objeto in FindObjectsByType<ObjetoSoltado>(FindObjectsSortMode.None))
        {
            if (objeto != null && objeto.NetworkObject != null && objeto.NetworkObject.IsSpawned)
                objeto.NetworkObject.Despawn(true);
        }

        AnnounceRestartClientRpc();
    }

    [ClientRpc]
    private void AnnounceRestartClientRpc()
    {
        Notifications.Show("Partida reiniciada");
    }
}
