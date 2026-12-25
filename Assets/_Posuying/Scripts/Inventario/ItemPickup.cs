using Unity.Netcode;
using UnityEngine;

// Objeto recogible del mundo. Necesita un Collider con IsTrigger y un NetworkObject.
//
// El servidor decide quien lo coge y lo mete directamente en su inventario (el
// inventario lo lleva el servidor y se replica a todos). El objeto no se destruye: se
// marca como recogido en una variable de red y se oculta en todas las maquinas.
public class ItemPickup : NetworkBehaviour
{
    public ItemData item;
    public int amount = 1;
    [Tooltip("Escopeta: cartuchos que da a quien ya lleva una. 0 = se coge siempre")]
    public int cartuchosSiYaLaTiene = 0;

    private readonly NetworkVariable<bool> taken = new NetworkVariable<bool>(
        false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    public override void OnNetworkSpawn()
    {
        if (IsServer && !OnlineSession.SigueLaPartida) Reponer();   // partida nueva
        taken.OnValueChanged += OnTakenChanged;
        ApplyTaken(taken.Value);
    }

    public override void OnNetworkDespawn()
    {
        taken.OnValueChanged -= OnTakenChanged;
    }

    private void OnTakenChanged(bool previous, bool current) => ApplyTaken(current);

    // Para el guardado del mundo al migrar de host
    public bool IsTaken => taken.Value;
    public void SetTaken(bool value)
    {
        if (IsServer) taken.Value = value;
    }

    private int _cantidadInicial;
    void Awake() => _cantidadInicial = amount;

    /// <summary>Partida nueva: vuelve a estar en su sitio.</summary>
    public void Reponer()
    {
        amount = _cantidadInicial;
        SetTaken(false);
    }

    private void ApplyTaken(bool isTaken)
    {
        foreach (var r in GetComponentsInChildren<Renderer>(true))
            r.enabled = !isTaken;

        foreach (var c in GetComponentsInChildren<Collider>(true))
            c.enabled = !isTaken;

        foreach (var l in GetComponentsInChildren<Light>(true))
            l.enabled = !isTaken;
    }

    // Stay y no Enter: si llegas abatido o con el inventario lleno, se coge en cuanto
    // puedas, sin tener que salir y volver a entrar
    void OnTriggerStay(Collider other)
    {
        if (!IsServer || !IsSpawned || taken.Value) return;

        // Solo jugadores de verdad y en pie: los NPC tambien llevan el tag Player
        var jugador = other.GetComponentInParent<NetworkPlayer>();
        if (jugador == null) return;
        var estado = jugador.GetComponent<PlayerDownedState>();
        if (estado != null && !estado.CanAct) return;

        // El inventario vive en el servidor, asi que lo anadimos aqui directamente
        Inventory inv = jugador.GetComponent<Inventory>();
        if (inv == null || item == null) return;

        // Todos salen con la escopeta: a quien ya la lleva, la del mapa le da cartuchos
        if (cartuchosSiYaLaTiene > 0 && inv.HasItem(item))
        {
            var suyas = jugador.GetComponent<Pertenencias>();
            if (suyas == null) return;
            taken.Value = true;
            suyas.RecibirMunicionClientRpc(TipoMunicion.Cartuchos, cartuchosSiYaLaTiene, true);
            return;
        }

        int leftover = inv.AddItem(item, amount);

        if (leftover > 0)
        {
            // No le cabia: el objeto se queda en el suelo
            amount = leftover;
            inv.AvisarNoCoge(item);
            return;
        }

        taken.Value = true;

        var pertenencias = jugador.GetComponent<Pertenencias>();
        if (pertenencias != null) pertenencias.AvisarClientRpc("Recoges: " + item.itemName);
    }
}
