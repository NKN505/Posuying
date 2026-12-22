using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

// Inventario del jugador, sincronizado por red.
//
// El SERVIDOR es el dueno del contenido (igual que la vida): los clientes piden
// cambios con RPCs y el servidor decide. Asi los dos jugadores ven lo mismo,
// nadie puede duplicar objetos, y el inventario sobrevive a un cambio de host.
//
// Los huecos son un unico array: los primeros 'hotbarSize' son el cinturon,
// el resto la mochila.
public class Inventory : NetworkBehaviour
{
    // Lo que viaja por red de cada hueco: un id de objeto y una cantidad
    public struct SlotData : INetworkSerializable, System.IEquatable<SlotData>
    {
        public int itemId;
        public int count;

        public bool IsEmpty => itemId < 0 || count <= 0;

        public static SlotData Empty => new SlotData { itemId = ItemDatabase.EmptyId, count = 0 };

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref itemId);
            serializer.SerializeValue(ref count);
        }

        public bool Equals(SlotData other) => itemId == other.itemId && count == other.count;
    }

    [Header("Catalogo")]
    [Tooltip("Necesario para traducir ids de red a objetos")]
    public ItemDatabase database;

    [Header("Configuracion")]
    [Tooltip("Huecos del cinturon (los que se ven abajo y se eligen con 1..N). " +
             "Son 4 para que encajen con la cruceta del mando.")]
    public int hotbarSize = 4;
    [Tooltip("Huecos de la mochila (se ven al abrir el inventario con TAB)")]
    public int backpackSize = 24;

    [Header("Equipo de salida")]
    [Tooltip("Lo que se lleva al empezar cada partida, en los primeros huecos del cinturon y en este orden")]
    public ItemData[] equipoInicial;

    // Las teclas de usar y soltar estan en Opciones > Controles (GameSettings)

    // Contenido: solo lo escribe el servidor
    private readonly NetworkList<SlotData> netSlots = new NetworkList<SlotData>();

    // Hueco elegido del cinturon: lo escribe su dueno (no hace falta molestar al servidor)
    private readonly NetworkVariable<int> netSelected = new NetworkVariable<int>(
        0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

    // Aviso para que la interfaz se refresque
    public System.Action OnInventoryChanged;

    private Character _character;

    public int TotalSlots => hotbarSize + backpackSize;
    public bool IsHotbarSlot(int index) => index >= 0 && index < hotbarSize;
    public int SelectedIndex => netSelected.Value;
    public int SlotCount => netSlots.Count;

    void Awake()
    {
        _character = GetComponent<Character>();
    }

    public override void OnNetworkSpawn()
    {
        if (IsServer)
        {
            // El servidor crea los huecos vacios una sola vez
            bool nuevo = netSlots.Count == 0;
            for (int i = netSlots.Count; i < TotalSlots; i++)
                netSlots.Add(SlotData.Empty);
            if (nuevo) DarEquipoInicial();
        }

        netSlots.OnListChanged += OnSlotsChanged;
        netSelected.OnValueChanged += OnSelectedChanged;

        OnInventoryChanged?.Invoke();
    }

    public override void OnNetworkDespawn()
    {
        DejarAlIrse();
        netSlots.OnListChanged -= OnSlotsChanged;
        netSelected.OnValueChanged -= OnSelectedChanged;
    }

    private void OnSlotsChanged(NetworkListEvent<SlotData> _) => OnInventoryChanged?.Invoke();
    private void OnSelectedChanged(int _, int __) => OnInventoryChanged?.Invoke();

    void Update()
    {
        // Solo el dueno maneja su inventario, y no mientras hay una ventana abierta
        if (!IsOwner || UIState.BlocksGameplay) return;

        for (int i = 0; i < hotbarSize; i++)
        {
            if (Input.GetKeyDown(KeyCode.Alpha1 + i))
                SelectSlot(i);
        }

        // Rueda del raton, o los botones de hueco anterior/siguiente (la cruceta en el mando)
        float scroll = Input.mouseScrollDelta.y;
        if (scroll > 0f || Controles.Pulsado(Accion.HuecoAnterior)) SelectSlot(SelectedIndex - 1);
        else if (scroll < 0f || Controles.Pulsado(Accion.HuecoSiguiente)) SelectSlot(SelectedIndex + 1);

        if (Controles.Pulsado(Accion.Usar)) Usar(SelectedIndex);
        if (Controles.Pulsado(Accion.Soltar)) SoltarElegido();
    }

    // Si el hueco elegido esta vacio pero llevas la bomba en otro, se suelta la bomba
    private void SoltarElegido()
    {
        var mision = MisionBomba.Instance;
        if (mision != null && GetSlot(SelectedIndex).IsEmpty) mision.PedirSoltar();
        else Soltar(SelectedIndex, 1);
    }

    // ---------- Pedir cosas (el dueno) ----------
    //
    // Cada peticion dice QUE objeto cree el jugador que hay en el hueco. Si en lo
    // que tarda en llegar ha cambiado (lo ha gastado, le ha entrado otra cosa), el
    // servidor no hace nada, en vez de usar o tirar lo que no era.

    /// <summary>Usa lo que hay en un hueco (por ahora, los botiquines).</summary>
    public void Usar(int index)
    {
        SlotData s = GetSlot(index);
        if (IsOwner && !s.IsEmpty) UsarServerRpc(index, s.itemId);
    }

    /// <summary>Deja en el suelo 'cantidad' unidades de un hueco.</summary>
    public void Soltar(int index, int cantidad)
    {
        SlotData s = GetSlot(index);
        if (!IsOwner || s.IsEmpty || cantidad <= 0) return;

        // La bomba va por su camino: la mision tiene que saber donde queda
        var mision = MisionBomba.Instance;
        if (mision != null && mision.itemBomba != null && GetItemAt(index) == mision.itemBomba) mision.PedirSoltar();
        else SoltarServerRpc(index, s.itemId, cantidad);
    }

    /// <summary>Mueve 'cantidad' unidades a otro hueco: ocupa, apila o intercambia.</summary>
    public void Mover(int from, int to, int cantidad)
    {
        SlotData s = GetSlot(from);
        if (IsOwner && !s.IsEmpty && from != to && cantidad > 0) MoverServerRpc(from, to, s.itemId, cantidad);
    }

    /// <summary>Pasa un hueco entero del cinturon a la mochila, o al reves.</summary>
    public void Traspasar(int index)
    {
        SlotData s = GetSlot(index);
        if (IsOwner && !s.IsEmpty) TraspasarServerRpc(index, s.itemId);
    }

    /// <summary>Junta las pilas y ordena la mochila. El cinturon no se toca.</summary>
    public void Ordenar()
    {
        if (IsOwner) OrdenarServerRpc();
    }

    // ---------- Atenderlas (el servidor) ----------

    // En el suelo o eliminado no se toca el inventario
    private bool PuedeActuar()
    {
        var estado = GetComponent<PlayerDownedState>();
        return estado == null || estado.CanAct;
    }

    private bool Sigue(int index, int itemId)
    {
        SlotData s = GetSlot(index);
        return !s.IsEmpty && s.itemId == itemId;
    }

    private int Tope(int itemId)
    {
        ItemData item = database != null ? database.GetItem(itemId) : null;
        return item != null ? Mathf.Max(1, item.maxStack) : 1;
    }

    private void Poner(int index, int itemId, int count)
    {
        netSlots[index] = count > 0 ? new SlotData { itemId = itemId, count = count } : SlotData.Empty;
    }

    [ServerRpc]
    private void UsarServerRpc(int index, int itemId)
    {
        if (!PuedeActuar() || !Sigue(index, itemId) || database == null) return;

        ItemData item = database.GetItem(itemId);
        if (item == null || item.type != ItemType.Consumable || item.healAmount <= 0f || _character == null) return;

        // Con la vida llena no se malgasta
        if (_character.GetHealth() >= _character.GetMaxHealth() - 0.5f)
        {
            Avisar("Ya tienes la vida al máximo");
            return;
        }
        _character.Heal(item.healAmount);
        Poner(index, itemId, GetSlot(index).count - 1);
    }

    // Un botiquin sale como botiquin; lo demas, como el propio objeto
    [ServerRpc]
    private void SoltarServerRpc(int index, int itemId, int cantidad)
    {
        if (!PuedeActuar() || !Sigue(index, itemId) || database == null || cantidad <= 0) return;

        ItemData item = database.GetItem(itemId);
        var catalogo = CatalogoObjetosSoltados.Instance;
        if (item == null || catalogo == null) return;
        if (MisionBomba.Instance != null && item == MisionBomba.Instance.itemBomba) return;

        int hay = GetSlot(index).count;
        cantidad = Mathf.Min(cantidad, hay);
        Vector3 donde = DondeSoltar();
        ObjetoSoltado suelto;

        if (item == catalogo.itemBotiquin && catalogo.botiquin != null)
        {
            suelto = catalogo.Soltar(catalogo.botiquin, donde);
            if (suelto != null) suelto.unidades = cantidad;
        }
        else
        {
            suelto = catalogo.Soltar(catalogo.mochila, donde);
            if (suelto != null)
            {
                suelto.PrepararMochila(OwnerClientId, NombreJugador(), new List<Vector2Int> { new Vector2Int(itemId, cantidad) });
                suelto.MostrarComoObjeto(itemId);   // que se vea la llave, no una mochila
            }
        }

        if (suelto == null) return;          // no se pudo crear: no se pierde el objeto
        suelto.BloquearPara(OwnerClientId, 3f);
        Poner(index, itemId, hay - cantidad);
    }

    // Un paso por delante, pero nunca al otro lado de una pared: ahi no habria quien lo cogiera
    private Vector3 DondeSoltar()
    {
        const float paso = 1.5f;
        Vector3 pecho = transform.position + Vector3.up;
        float libre = paso;
        foreach (var g in Physics.SphereCastAll(pecho, 0.2f, transform.forward, paso, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            if (g.collider.GetComponentInParent<Character>() == null) libre = Mathf.Min(libre, g.distance);
        return transform.position + transform.forward * Mathf.Max(0f, libre - 0.1f);
    }

    [ServerRpc]
    private void MoverServerRpc(int from, int to, int itemId, int cantidad)
    {
        if (!PuedeActuar() || from == to || cantidad <= 0 || to < 0 || to >= netSlots.Count || !Sigue(from, itemId)) return;

        SlotData origen = netSlots[from], destino = netSlots[to];
        cantidad = Mathf.Min(cantidad, origen.count);

        // Vacio, o del mismo objeto y con sitio: pasa lo que quepa
        if (destino.IsEmpty || (destino.itemId == itemId && destino.count < Tope(itemId)))
        {
            int habia = destino.IsEmpty ? 0 : destino.count;
            int pasan = Mathf.Min(cantidad, Tope(itemId) - habia);
            if (pasan <= 0) return;
            Poner(to, itemId, habia + pasan);
            Poner(from, itemId, origen.count - pasan);
            return;
        }

        // Ocupado por otra cosa: se cambian, pero solo si se mueve la pila entera
        if (cantidad < origen.count || destino.itemId == itemId) return;
        netSlots[to] = origen;
        netSlots[from] = destino;
    }

    [ServerRpc]
    private void TraspasarServerRpc(int index, int itemId)
    {
        if (!PuedeActuar() || !Sigue(index, itemId)) return;

        int ini = IsHotbarSlot(index) ? hotbarSize : 0;
        int fin = IsHotbarSlot(index) ? netSlots.Count : hotbarSize;
        int habia = netSlots[index].count;
        int quedan = Repartir(itemId, habia, ini, fin);
        if (quedan == habia) Avisar(ini == 0 ? "El cinturón está lleno" : "La mochila está llena");
        else Poner(index, itemId, quedan);
    }

    [ServerRpc]
    private void OrdenarServerRpc()
    {
        if (!PuedeActuar() || database == null) return;

        // Se cuenta lo que hay, se ordena y se vuelve a colocar de una vez
        var total = new SortedDictionary<int, int>();
        for (int i = hotbarSize; i < netSlots.Count; i++)
            if (!netSlots[i].IsEmpty)
                total[netSlots[i].itemId] = (total.TryGetValue(netSlots[i].itemId, out int n) ? n : 0) + netSlots[i].count;

        var ids = new List<int>(total.Keys);
        ids.Sort((a, b) =>
        {
            ItemData x = database.GetItem(a), y = database.GetItem(b);
            int t = Prioridad(x).CompareTo(Prioridad(y));
            return t != 0 ? t : a.CompareTo(b);
        });

        var nuevos = new List<SlotData>();
        foreach (int id in ids)
            for (int q = total[id]; q > 0; q -= Tope(id))
                nuevos.Add(new SlotData { itemId = id, count = Mathf.Min(q, Tope(id)) });
        if (nuevos.Count > netSlots.Count - hotbarSize) return;   // no deberia pasar; antes que perder algo, nada

        for (int i = hotbarSize; i < netSlots.Count; i++)
        {
            SlotData s = i - hotbarSize < nuevos.Count ? nuevos[i - hotbarSize] : SlotData.Empty;
            if (!netSlots[i].Equals(s)) netSlots[i] = s;
        }
    }

    // Armas, curas y luego lo demas (llaves, tarjetas)
    private static int Prioridad(ItemData item) =>
        item == null ? 9 : item.type == ItemType.Weapon ? 0 : item.type == ItemType.Consumable ? 1 : 2;

    private void Avisar(string texto)
    {
        var pertenencias = GetComponent<Pertenencias>();
        if (pertenencias != null) pertenencias.AvisarClientRpc(texto);
    }

    private float _avisoLlenoHasta;

    /// <summary>Servidor: no le cabe lo que tiene a los pies. Se le dice, pero no en cada frame.</summary>
    public void AvisarLleno(string que)
    {
        if (!IsServer || Time.time < _avisoLlenoHasta) return;
        _avisoLlenoHasta = Time.time + 5f;
        Avisar("Inventario lleno: no puedes coger " + que);
    }

    /// <summary>Servidor: por que se queda en el suelo lo que tiene a los pies.</summary>
    public void AvisarNoCoge(ItemData item)
    {
        if (!YaLaLleva(item)) { AvisarLleno(item.itemName); return; }
        if (!IsServer || Time.time < _avisoLlenoHasta) return;
        _avisoLlenoHasta = Time.time + 5f;
        Avisar("Ya llevas una: " + item.itemName);
    }

    private string NombreJugador()
    {
        var nombre = GetComponent<PlayerName>();
        return nombre != null ? nombre.Name : "un compañero";
    }

    // ---------- Lectura (para la interfaz) ----------

    public SlotData GetSlot(int index)
    {
        if (index < 0 || index >= netSlots.Count) return SlotData.Empty;
        return netSlots[index];
    }

    public ItemData GetItemAt(int index)
    {
        if (database == null) return null;
        return database.GetItem(GetSlot(index).itemId);
    }

    // ---------- Acciones del jugador ----------

    public void SelectSlot(int index)
    {
        if (!IsOwner) return;
        netSelected.Value = ((index % hotbarSize) + hotbarSize) % hotbarSize;
    }

    // ---------- Logica del servidor ----------

    // Anade objetos. Solo servidor. Devuelve cuantos NO cupieron.
    public int AddItem(ItemData item, int amount = 1)
    {
        if (!IsServer || item == null || amount <= 0) return amount;
        if (database == null)
        {
            Debug.LogError("El inventario no tiene catalogo (ItemDatabase) asignado.");
            return amount;
        }

        int id = database.GetId(item);
        if (id < 0) return amount;

        // De cada arma se lleva una: la segunda no serviria de nada y se la quitaria a otro
        if (YaLaLleva(item)) return amount;
        return Repartir(id, amount, 0, netSlots.Count);   // el cinturon va antes en la lista
    }

    /// <summary>Es un arma y ya tiene una igual.</summary>
    public bool YaLaLleva(ItemData item) => item != null && item.type == ItemType.Weapon && HasItem(item);

    // Mete unidades en los huecos [ini, fin): primero completa pilas del mismo
    // objeto y luego ocupa vacios. Devuelve las que no han cabido.
    private int Repartir(int id, int amount, int ini, int fin)
    {
        int tope = Tope(id);
        for (int vuelta = 0; vuelta < 2; vuelta++)
            for (int i = ini; i < fin && amount > 0; i++)
            {
                SlotData s = netSlots[i];
                bool vale = vuelta == 0 ? !s.IsEmpty && s.itemId == id && s.count < tope : s.IsEmpty;
                if (!vale) continue;

                int habia = s.IsEmpty ? 0 : s.count;
                int pasan = Mathf.Min(tope - habia, amount);
                Poner(i, id, habia + pasan);
                amount -= pasan;
            }
        return amount;
    }

    // Quita objetos. Solo servidor. Devuelve cuantos se han quitado de verdad.
    public int RemoveItem(ItemData item, int amount = 1)
    {
        if (!IsServer || item == null || database == null || amount <= 0) return 0;

        int id = database.GetId(item);
        if (id < 0) return 0;

        int quitados = 0;
        for (int i = 0; i < netSlots.Count && quitados < amount; i++)
        {
            SlotData slot = netSlots[i];
            if (slot.IsEmpty || slot.itemId != id) continue;

            int n = Mathf.Min(slot.count, amount - quitados);
            slot.count -= n;
            quitados += n;
            netSlots[i] = slot.count > 0 ? slot : SlotData.Empty;
        }
        return quitados;
    }

    public bool HasItem(ItemData item)
    {
        if (item == null || database == null) return false;
        int id = database.GetId(item);
        if (id < 0) return false;

        for (int i = 0; i < netSlots.Count; i++)
            if (!netSlots[i].IsEmpty && netSlots[i].itemId == id) return true;
        return false;
    }

    // ---------- Guardado / restauracion (migracion de host) ----------

    public List<Vector2Int> ExportSlots()
    {
        var list = new List<Vector2Int>();
        for (int i = 0; i < netSlots.Count; i++)
            list.Add(new Vector2Int(netSlots[i].itemId, netSlots[i].count));
        return list;
    }

    public void ImportSlots(List<Vector2Int> list)
    {
        if (!IsServer || list == null) return;

        // Lo guardado puede venir de otra version: ids que ya no existen o pilas mas
        // grandes que el tope de ahora. Lo que no encaja en su hueco se recoloca.
        var sobra = new List<Vector2Int>();
        for (int i = 0; i < netSlots.Count; i++) netSlots[i] = SlotData.Empty;
        for (int i = 0; i < list.Count; i++)
        {
            int id = list[i].x, n = list[i].y;
            if (n <= 0 || database == null || database.GetItem(id) == null) continue;
            int cabe = i < netSlots.Count ? Mathf.Min(n, Tope(id)) : 0;
            if (cabe > 0) Poner(i, id, cabe);
            if (n > cabe) sobra.Add(new Vector2Int(id, n - cabe));
        }
        foreach (var s in sobra) Repartir(s.x, s.y, 0, netSlots.Count);
    }

    /// <summary>Partida nueva: sin nada encima. Solo servidor.</summary>
    public void Vaciar()
    {
        if (IsServer) ImportSlots(new List<Vector2Int>());
    }

    /// <summary>Al caer: saca lo que va a la mochila y deja en su hueco lo que se conserva. Solo servidor.</summary>
    public List<Vector2Int> SacarAlCaer()
    {
        var fuera = new List<Vector2Int>();
        if (!IsServer) return fuera;
        for (int i = 0; i < netSlots.Count; i++)
        {
            if (netSlots[i].IsEmpty || SeConserva(netSlots[i].itemId)) continue;
            fuera.Add(new Vector2Int(netSlots[i].itemId, netSlots[i].count));
            netSlots[i] = SlotData.Empty;
        }
        return fuera;
    }

    private bool SeConserva(int itemId)
    {
        ItemData item = database != null ? database.GetItem(itemId) : null;
        return item != null && item.seConservaAlCaer;
    }

    /// <summary>Lo que se lleva de salida, si no lo tiene ya. Solo servidor.</summary>
    public void DarEquipoInicial()
    {
        if (!IsServer || database == null || equipoInicial == null) return;
        foreach (var item in equipoInicial)
        {
            int id = item != null ? database.GetId(item) : -1;
            if (id < 0 || HasItem(item)) continue;
            Repartir(id, 1, 0, netSlots.Count);
        }
    }

    // Quien se va de la partida deja aqui lo que llevaba: puede ser la llave que necesitan los demas
    private void DejarAlIrse()
    {
        var red = NetworkManager;
        if (!IsServer || red == null || red.ShutdownInProgress || OwnerClientId == red.LocalClientId) return;
        if (!SalaEspera.EnJuego || (MatchManager.Instance != null && MatchManager.Instance.MatchOver)) return;

        var catalogo = CatalogoObjetosSoltados.Instance;
        var deja = ExportSlots();
        deja.RemoveAll(o => SeConserva(o.x));      // la pistola la tienen todos
        if (catalogo != null) catalogo.SoltarMochilaDe(OwnerClientId, NombreJugador(), transform.position, deja);
    }
}
