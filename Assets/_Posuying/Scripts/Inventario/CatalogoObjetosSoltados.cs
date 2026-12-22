using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

// Los prefabs de lo que puede quedar tirado en el suelo (municion, botiquin y la
// mochila de un jugador caido), en un solo sitio de la escena.
//
// Asi los enemigos y los jugadores no tienen que llevar cada uno sus referencias:
// se cambia el aspecto de la municion aqui y vale para todos.
// Todos los prefabs tienen que estar en la lista de Network Prefabs.
public class CatalogoObjetosSoltados : MonoBehaviour
{
    public static CatalogoObjetosSoltados Instance { get; private set; }

    public ObjetoSoltado municion;
    [Tooltip("Municion de escopeta")]
    public ObjetoSoltado cartuchos;
    public ObjetoSoltado botiquin;
    public ObjetoSoltado mochila;

    [Header("Inventario")]
    [Tooltip("El catalogo de objetos: lo que hay en el suelo necesita traducir el numero que " +
             "viaja por red al objeto (y a su modelo) en todas las maquinas.")]
    public ItemDatabase database;

    [Tooltip("El botiquin como objeto del inventario. Con esto, los botiquines del suelo " +
             "se guardan en el inventario en vez de curar al pisarlos. Vacio = como antes.")]
    public ItemData itemBotiquin;

    [Tooltip("Las cuatro llaves como objetos del inventario, en el orden de KeyType: " +
             "Casco, Espada, Escudo, Armadura. Vacio = las llaves no aparecen en el inventario.")]
    public ItemData[] itemsLlave;

    [Tooltip("Las tarjetas de acceso como objetos del inventario, en el orden de ColorTarjeta: " +
             "Azul, Roja. Vacio = las tarjetas no aparecen en el inventario.")]
    public ItemData[] itemsTarjeta;

    /// <summary>El objeto de inventario de una tarjeta, o null si no esta configurado.</summary>
    public static ItemData ItemDeTarjeta(ColorTarjeta color)
    {
        var c = Instance;
        int i = (int)color;
        return c != null && c.itemsTarjeta != null && i >= 0 && i < c.itemsTarjeta.Length ? c.itemsTarjeta[i] : null;
    }

    /// <summary>True si ese jugador lleva ese objeto en el inventario. Solo servidor.</summary>
    public static bool LoLleva(ulong clientId, ItemData item)
    {
        if (item == null) return false;
        foreach (var player in NetworkPlayer.AllPlayers)
        {
            if (player == null || player.OwnerClientId != clientId) continue;
            var inventario = player.GetComponent<Inventory>();
            if (inventario != null && inventario.HasItem(item)) return true;
        }
        return false;
    }

    /// <summary>El objeto de inventario de una llave, o null si no esta configurado.</summary>
    public static ItemData ItemDeLlave(KeyType tipo)
    {
        var c = Instance;
        int i = (int)tipo;
        return c != null && c.itemsLlave != null && i >= 0 && i < c.itemsLlave.Length ? c.itemsLlave[i] : null;
    }

    void Awake()
    {
        Instance = this;
    }

    /// <summary>Lo que llevaba un jugador que se ha ido, en una mochila donde estaba. Espera un
    /// frame: Netcode aun esta retirando a ese jugador y no es momento de crear nada.</summary>
    public void SoltarMochilaDe(ulong dueno, string nombre, Vector3 donde, List<Vector2Int> objetos)
    {
        var bomba = MisionBomba.Instance != null ? MisionBomba.Instance.itemBomba : null;
        objetos.RemoveAll(o => o.y <= 0 || database == null || database.GetItem(o.x) == null ||
                               database.GetItem(o.x) == bomba);   // la bomba vuelve sola a su sitio
        if (objetos.Count > 0 && isActiveAndEnabled) StartCoroutine(SoltarLuego(dueno, nombre, donde, objetos));
    }

    private IEnumerator SoltarLuego(ulong dueno, string nombre, Vector3 donde, List<Vector2Int> objetos)
    {
        yield return null;
        var m = Soltar(mochila, donde);
        if (m != null) m.PrepararMochila(dueno, nombre, objetos);
    }

    /// <summary>El prefab de cada tipo de objeto del suelo.</summary>
    public ObjetoSoltado Prefab(TipoSoltado tipo) =>
        tipo == TipoSoltado.Municion ? municion : tipo == TipoSoltado.Cartuchos ? cartuchos : tipo == TipoSoltado.Botiquin ? botiquin : mochila;

    // Crea el objeto en red, apoyado en el suelo bajo 'posicion'. Solo servidor.
    public ObjetoSoltado Soltar(ObjetoSoltado prefab, Vector3 posicion)
    {
        var nm = NetworkManager.Singleton;
        if (prefab == null || nm == null || !nm.IsServer) return null;

        // Buscar el suelo: sin esto un enemigo que muere en el aire (el saltarin)
        // dejaria la municion flotando. Se descartan los personajes: el rayo
        // chocaba con la capsula del propio enemigo y la caja salia a 1,9 m.
        var golpes = Physics.RaycastAll(posicion + Vector3.up * 1f, Vector3.down, 20f,
                                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        float mejor = float.NegativeInfinity;
        foreach (var g in golpes)
        {
            if (g.collider.GetComponentInParent<Character>() != null) continue;
            if (g.point.y > mejor) { mejor = g.point.y; posicion = g.point; }
        }

        var objeto = Instantiate(prefab, posicion, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
        objeto.NetworkObject.Spawn(true);
        return objeto;
    }
}
