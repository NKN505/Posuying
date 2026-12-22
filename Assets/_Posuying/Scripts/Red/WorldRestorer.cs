using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

// Fotografia el mundo mientras somos host, y lo reconstruye si nos toca serlo
// tras una migracion.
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
    private readonly Dictionary<string, WorldState.PlayerState> _pendingPlayers =
        new Dictionary<string, WorldState.PlayerState>();

    void Awake()
    {
        Instance = this;
    }

    // ---------- Fotografiar (se ejecuta en el host actual) ----------

    public WorldState Capture()
    {
        var state = new WorldState();

        // Jugadores: vida e inventario, identificados por su id estable
        foreach (var player in NetworkPlayer.AllPlayers)
        {
            if (player == null) continue;

            var idComponent = player.GetComponent<PersistentPlayerId>();
            var inventory = player.GetComponent<Inventory>();
            if (idComponent == null || string.IsNullOrEmpty(idComponent.Id)) continue;

            state.players.Add(new WorldState.PlayerState
            {
                persistentId = idComponent.Id,
                health = player.GetHealth(),
                posicion = player.transform.position,
                slots = inventory != null ? inventory.ExportSlots() : new List<Vector2Int>()
            });
        }

        // Vidas, tercio alcanzado y mision de la bomba
        if (MatchManager.Instance != null && MatchManager.Instance.IsSpawned)
        {
            state.match.valid = true;
            state.match.lives = MatchManager.Instance.Lives;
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
            puesto = puesto ?? Vector3.zero
        });
    }

    // ---------- Reconstruir (se ejecuta en el host nuevo) ----------

    public void ApplySnapshot(WorldState state)
    {
        _pending = state;

        _pendingPlayers.Clear();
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

        RestoreEnemies();
        RestorePickups();
        RestoreSuelo();
        RestorePlayersAlreadyHere();

        Debug.Log("Mundo reconstruido tras la migracion de host.");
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

        // Si la partida ya estaba empezada, nada de volver a la sala de espera. Si
        // seguian en la sala, se sigue en la sala (antes se empezaba siempre: el
        // guardado marca "valido" en cuanto existe la partida, tambien en la sala)
        if (SalaEspera.Instance != null && SalaEspera.PartidaEmpezada) SalaEspera.Instance.EmpezarAhora();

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
                                  e.vigilante ? e.puesto : (Vector3?)null);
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

        if (character != null)
            character.SetHealth(saved.health);

        if (inventory != null)
            inventory.ImportSlots(saved.slots);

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
