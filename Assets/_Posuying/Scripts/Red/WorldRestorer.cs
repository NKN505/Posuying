using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

// Fotografia el mundo mientras somos host, y lo reconstruye si nos toca serlo
// tras una migracion.
//
// La foto llega al nuevo anfitrion por dos caminos:
//   - por la propia partida: el anfitrion la manda a todos cada pocos segundos y al
//     salir, y cada maquina guarda la ultima. Es la que se usa.
//   - por la nube de Unity (WorldMigrationHandler): solo si no hay copia, porque se
//     estaba entrando. No basta con ella: a veces falla la subida (y el SDK ya no lo
//     vuelve a intentar) o la descarga, y se perdian los inventarios y los enemigos.
//
// Se pone en el objeto NetworkManager de la escena.
public class WorldRestorer : MonoBehaviour
{
    public static WorldRestorer Instance { get; private set; }

    [Tooltip("Segundos de espera antes de reconstruir, para que la red se asiente")]
    public float restoreDelay = 1f;

    [Tooltip("Segundos que se espera a los que faltan antes de dejar sus cosas en el suelo")]
    public float esperaAusentes = 60f;

    private WorldState _pending;                       // estado recibido, aun por aplicar
    private bool _yaVista;                             // esta maquina ya tenia la partida delante
    private readonly Dictionary<string, WorldState.PlayerState> _pendingPlayers =
        new Dictionary<string, WorldState.PlayerState>();

    void Awake()
    {
        Instance = this;
    }

    /// <summary>Hay una foto por aplicar, y es de ese mapa del Arcade.</summary>
    public static bool HayFotoDe(long mapa) =>
        Instance != null && Instance._pending != null && Instance._pending.match.mapaArcade == mapa;

    /// <summary>Partida nueva: nada de lo que quedara por devolver de otra.</summary>
    public void Olvidar()
    {
        StopAllCoroutines();
        _pending = null;
        _pendingPlayers.Clear();
        _copia = null;
    }

    // ---------- La copia de cada jugador ----------

    private const float CadaCopia = 4f;
    private float _proximaCopia;
    private int _conectados;

    private byte[] _copia;             // la ultima que mando el anfitrion
    private string _copiaDe;           // de que sesion es
    private float _copiaCuando;

    /// <summary>Ya hay una foto lista para reconstruir la partida.</summary>
    public bool TieneFoto => _pending != null;

    void Update()
    {
        var nm = NetworkManager.Singleton;
        int conectados = nm != null && nm.IsServer && OnlineSession.IdSesion != null ? nm.ConnectedClientsIds.Count : 0;
        if (conectados > _conectados) _proximaCopia = Time.unscaledTime + 1f;   // quien entra, que la tenga ya
        _conectados = conectados;
        if (conectados < 2 || Time.unscaledTime < _proximaCopia) return;

        _proximaCopia = Time.unscaledTime + CadaCopia;
        Repartir();
    }

    /// <summary>El anfitrion manda a todos la partida tal y como esta ahora.</summary>
    public void Repartir()
    {
        if (MatchManager.Instance == null || !MatchManager.Instance.IsSpawned) return;
        try { MatchManager.Instance.MandarFoto(Capture().ToBytes()); }
        catch (System.Exception e) { Debug.LogWarning("[Red] No se pudo mandar la foto de la partida: " + e.Message); }
    }

    public void GuardarCopia(byte[] foto)
    {
        _copia = foto;
        _copiaDe = OnlineSession.IdSesion;
        _copiaCuando = Time.unscaledTime;
    }

    /// <summary>Nos toca ser el anfitrion: a reconstruir desde la ultima copia, si la hay.</summary>
    public void UsarCopia()
    {
        if (_copia == null || _copiaDe != OnlineSession.IdSesion) return;
        Debug.Log("[Red] Seguimos con la foto que mandó el anfitrión (" + _copia.Length + " bytes, de hace " +
                  (Time.unscaledTime - _copiaCuando).ToString("0.0") + " s)");
        ApplySnapshot(WorldState.FromBytes(_copia));
    }

    // ---------- Fotografiar (se ejecuta en el host actual) ----------

    public WorldState Capture()
    {
        // Recien llegados a anfitrion, el mundo aun esta a medio reconstruir: vale la de antes
        if (_pending != null) return _pending;

        var state = new WorldState();

        // Jugadores: vida e inventario, identificados por su id estable
        foreach (var player in NetworkPlayer.AllPlayers)
        {
            if (player == null) continue;

            var idComponent = player.GetComponent<PersistentPlayerId>();
            var inventory = player.GetComponent<Inventory>();
            if (idComponent == null || string.IsNullOrEmpty(idComponent.Id)) continue;

            var jugador = new WorldState.PlayerState
            {
                persistentId = idComponent.Id,
                health = player.GetHealth(),
                posicion = player.transform.position,
                slots = inventory != null ? inventory.ExportSlots() : new List<Vector2Int>()
            };
            if (EstadisticasPartida.Instance != null) EstadisticasPartida.Instance.Guardar(player.OwnerClientId, jugador);
            state.players.Add(jugador);
        }

        // Quien no ha vuelto tras el ultimo cambio de anfitrion: sus cosas siguen esperandole
        foreach (var p in _pendingPlayers.Values)
            if (!state.players.Exists(o => o.persistentId == p.persistentId)) state.players.Add(p);

        // Vidas, tercio alcanzado, mision de la bomba y mapa del Arcade
        if (MatchManager.Instance != null && MatchManager.Instance.IsSpawned)
        {
            state.match.valid = true;
            state.match.enJuego = SalaEspera.EnJuego;
            state.match.lives = MatchManager.Instance.Lives;
            if (EstadisticasPartida.Instance != null) state.match.segundosJugados = EstadisticasPartida.Instance.Segundos;
            if (ModoArcade.Instance != null) ModoArcade.Instance.Guardar(state.match);
            if (ModoTwitch.Instance != null) ModoTwitch.Instance.Guardar(state.match);
            if (ProgresoTercios.Instance != null) state.match.tercio = ProgresoTercios.Instance.TercioAlcanzado;
            if (MisionBomba.Instance != null) MisionBomba.Instance.Guardar(state.match);
        }

        // La bomba no se guarda dentro de ningun inventario: si alguien la llevaba,
        // tras la migracion aparece en el suelo donde estaba (lo anota Guardar).
        if (MisionBomba.Instance != null && MisionBomba.Instance.itemBomba != null)
        {
            var catalogo = FindFirstObjectByType<CatalogoObjetosSoltados>();
            int idBomba = catalogo != null && catalogo.database != null
                        ? catalogo.database.GetId(MisionBomba.Instance.itemBomba) : -1;
            if (idBomba >= 0)
                foreach (var p in state.players)
                    for (int i = 0; i < p.slots.Count; i++)
                        if (p.slots[i].x == idBomba) p.slots[i] = new Vector2Int(ItemDatabase.EmptyId, 0);
        }

        // Enemigos vivos
        var director = FindFirstObjectByType<HordeDirector>();
        if (director != null)
        {
            foreach (var enemy in director.AliveEnemies) Guardar(state, enemy, null);

            // Los del alijo van aparte de la horda, y tienen que seguir sin saber de nadie
            for (int i = 0; i < director.Vigilantes.Count; i++)
                Guardar(state, director.Vigilantes[i], director.PuestoDe(i));
        }

        // Recogibles del escenario: solo si estan cogidos o no
        foreach (var heal in FindObjectsByType<HealPickup>(FindObjectsSortMode.None))
            state.pickups.Add(new WorldState.PickupState
            {
                sceneObjectId = SceneObjectKey(heal.gameObject),
                taken = heal.IsTaken
            });

        foreach (var item in FindObjectsByType<ItemPickup>(FindObjectsSortMode.None))
            state.pickups.Add(new WorldState.PickupState
            {
                sceneObjectId = SceneObjectKey(item.gameObject),
                taken = item.IsTaken
            });

        // Lo que hay tirado: una mochila puede tener la llave que falta
        foreach (var o in FindObjectsByType<ObjetoSoltado>(FindObjectsSortMode.None))
            if (o.IsSpawned) state.suelo.Add(o.Guardar());

        return state;
    }

    private static void Guardar(WorldState state, EnemyBehaviour enemy, Vector3? puesto)
    {
        if (enemy == null || enemy.prefabIndex < 0 || enemy.IsDead) return;

        state.enemies.Add(new WorldState.EnemyState
        {
            prefabIndex = enemy.prefabIndex,
            position = enemy.transform.position,
            yaw = enemy.transform.eulerAngles.y,
            health = enemy.GetHealth(),
            maxHealth = enemy.GetMaxHealth(),
            vigilante = puesto != null,
            puesto = puesto ?? Vector3.zero,
            nombre = enemy.Nombre
        });
    }

    // ---------- Reconstruir (se ejecuta en el host nuevo) ----------

    public void ApplySnapshot(WorldState state)
    {
        Olvidar();
        _pending = state;
        // Se mira ahora, antes de que arranque la red: despues ya la ve cualquiera
        _yaVista = OnlineSession.SigueLaPartida;

        foreach (var p in state.players)
            if (!string.IsNullOrEmpty(p.persistentId))
                _pendingPlayers[p.persistentId] = p;

        StartCoroutine(RestoreWorldWhenReady());
    }

    private IEnumerator RestoreWorldWhenReady()
    {
        // Esperar a ser servidor de verdad y a que la red respire
        float timeout = 20f;
        while (timeout > 0f &&
               (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer))
        {
            timeout -= Time.deltaTime;
            yield return null;
        }

        if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer)
        {
            Debug.LogWarning("No somos el nuevo host: no hay nada que reconstruir.");
            Olvidar();
            yield break;
        }

        yield return new WaitForSeconds(restoreDelay);

        RestoreMatch();

        // En Arcade el mapa se vuelve a construir: sin suelo ni NavMesh, los enemigos
        // y los objetos caerian al vacio
        timeout = 30f;
        while (timeout > 0f && ModoArcade.Activo && !ModoArcade.Instance.MapaListo)
        {
            timeout -= Time.deltaTime;
            yield return null;
        }
        // Nos hemos ido mientras tanto
        if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer) { Olvidar(); yield break; }

        // Si justo antes se habia pasado de nivel, los enemigos y los objetos de la foto son
        // de un mapa que ya no existe
        if (_pending.match.mapaArcade == ModoArcade.MapaActual)
        {
            RestoreEnemies();
            RestoreSuelo();
        }
        RestorePickups();
        RestorePlayersAlreadyHere();
        Key.RepartirPerdidas(LoTieneAlguien);
        Tarjeta.RepartirPerdidas(LoTieneAlguien);

        Debug.Log("[Red] Partida reconstruida: " + _pending.players.Count + " jugadores, " + _pending.enemies.Count +
                  " enemigos y " + _pending.suelo.Count + " objetos en el suelo");
        _pending = null;

        // Quien no ha vuelto (el anfitrion que se fue, casi siempre) deja sus cosas donde
        // estaba. Ya no se le guarda sitio: si vuelve luego, estan en el suelo, no repetidas.
        yield return new WaitForSeconds(esperaAusentes);
        var catalogo = CatalogoObjetosSoltados.Instance;
        if (catalogo == null || NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer) yield break;
        foreach (var p in _pendingPlayers.Values)
            catalogo.SoltarMochilaDe(ulong.MaxValue, "un compañero", p.posicion, p.slots);
        _pendingPlayers.Clear();
    }

    private void RestoreMatch()
    {
        if (_pending == null || !_pending.match.valid) return;
        if (EstadisticasPartida.Instance != null) EstadisticasPartida.Instance.SeguirDesde(_pending.match.segundosJugados);

        // Lo normal: esta maquina ya tenia la partida delante y sus valores (fase, vidas,
        // avance, mision, mapa) son mas nuevos que los de la foto. Ver OnlineSession.SigueLaPartida
        if (_yaVista) return;

        // Estaba entrando justo cuando se fue el anfitrion: todo lo que sabe es la foto
        if (ModoArcade.Instance != null) ModoArcade.Instance.Restaurar(_pending.match);
        if (ModoTwitch.Instance != null) ModoTwitch.Instance.Restaurar(_pending.match);
        if (SalaEspera.Instance != null && _pending.match.enJuego) SalaEspera.Instance.EmpezarAhora();
        if (MatchManager.Instance != null) MatchManager.Instance.RestaurarVidas(_pending.match.lives);
        if (ProgresoTercios.Instance != null) ProgresoTercios.Instance.Restaurar(_pending.match.tercio);
        if (MisionBomba.Instance != null) MisionBomba.Instance.Restaurar(_pending.match);
    }

    private void RestoreEnemies()
    {
        if (_pending == null) return;

        var director = FindFirstObjectByType<HordeDirector>();
        if (director == null) return;

        foreach (var e in _pending.enemies)
            director.RestoreEnemy(e.prefabIndex, e.position, e.yaw, e.health, e.maxHealth,
                                  e.vigilante ? e.puesto : (Vector3?)null, e.nombre);
    }

    private void RestorePickups()
    {
        if (_pending == null) return;

        var taken = new Dictionary<uint, bool>();
        foreach (var p in _pending.pickups)
            taken[p.sceneObjectId] = p.taken;

        foreach (var heal in FindObjectsByType<HealPickup>(FindObjectsSortMode.None))
            if (taken.TryGetValue(SceneObjectKey(heal.gameObject), out bool wasTaken))
                heal.SetTaken(wasTaken);

        foreach (var item in FindObjectsByType<ItemPickup>(FindObjectsSortMode.None))
            if (taken.TryGetValue(SceneObjectKey(item.gameObject), out bool wasTaken))
                item.SetTaken(wasTaken);
    }

    private void RestoreSuelo()
    {
        var catalogo = CatalogoObjetosSoltados.Instance;
        if (_pending == null || catalogo == null) return;

        foreach (var s in _pending.suelo)
        {
            var o = catalogo.Soltar(catalogo.Prefab((TipoSoltado)s.tipo), s.posicion);
            if (o != null) o.Restaurar(s);
        }
    }

    // En el inventario de alguien, en el de quien aun no ha vuelto o en el suelo
    private bool LoTieneAlguien(ItemData item)
    {
        var catalogo = CatalogoObjetosSoltados.Instance;
        if (item == null || catalogo == null || catalogo.database == null) return false;
        int id = catalogo.database.GetId(item);

        foreach (var player in NetworkPlayer.AllPlayers)
        {
            var inventario = player != null ? player.GetComponent<Inventory>() : null;
            if (inventario != null && inventario.HasItem(item)) return true;
        }
        foreach (var p in _pendingPlayers.Values)
            if (p.slots.Exists(s => s.x == id && s.y > 0)) return true;
        foreach (var o in FindObjectsByType<ObjetoSoltado>(FindObjectsSortMode.None))
            if (o.IsSpawned && o.Lleva(id)) return true;
        return false;
    }

    // Los jugadores cuyo id llego ANTES que el estado guardado se quedaban sin
    // restaurar (PersistentPlayerId solo avisa una vez). Se repasan aqui, ya
    // siendo servidor. RestorePlayer quita a cada uno de la lista, asi que no
    // se restaura a nadie dos veces.
    private void RestorePlayersAlreadyHere()
    {
        foreach (var player in NetworkPlayer.AllPlayers)
        {
            if (player == null) continue;

            var id = player.GetComponent<PersistentPlayerId>();
            if (id == null || string.IsNullOrEmpty(id.Id)) continue;

            RestorePlayer(id.Id, player, player.GetComponent<Inventory>());
        }
    }

    // Lo llama PersistentPlayerId cuando el servidor descubre quien es cada jugador
    public void RestorePlayer(string persistentId, Character character, Inventory inventory)
    {
        if (!_pendingPlayers.TryGetValue(persistentId, out var saved)) return;

        if (inventory != null)
            inventory.ImportSlots(saved.slots);

        if (character != null)
        {
            // Quien estaba en el suelo sigue en el suelo. Con la vida a cero y de pie no
            // habia golpe que lo matara: se quedaba inmortal.
            var abatido = character.GetComponent<PlayerDownedState>();
            if (saved.health > 0f || abatido == null) character.SetHealth(saved.health);
            else abatido.GoDown();

            // Despues de tumbarlo, que eso suma una caida
            if (EstadisticasPartida.Instance != null) EstadisticasPartida.Instance.Devolver(character.OwnerClientId, saved);
        }

        _pendingPlayers.Remove(persistentId);   // solo se restaura una vez
        Debug.Log("Restaurado el estado del jugador " + persistentId);
    }

    // Identificador estable de un objeto colocado en la escena.
    // Usamos nombre + posicion redondeada: igual en todas las maquinas y entre
    // ejecuciones, mientras no se muevan los objetos en el editor.
    private static uint SceneObjectKey(GameObject go)
    {
        Vector3 p = go.transform.position;
        string key = go.name + "|" +
                     Mathf.RoundToInt(p.x * 100f) + "|" +
                     Mathf.RoundToInt(p.y * 100f) + "|" +
                     Mathf.RoundToInt(p.z * 100f);

        unchecked
        {
            uint hash = 2166136261;
            foreach (char c in key)
            {
                hash ^= c;
                hash *= 16777619;
            }
            return hash;
        }
    }
}
