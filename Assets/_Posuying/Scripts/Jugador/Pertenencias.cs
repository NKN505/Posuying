using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

// Lo que lleva encima el jugador cuando cae, y la municion que recoge.
//
// Al gastar una vida o quedar eliminado, el inventario y la municion se quedan en
// una mochila en el suelo, donde cayo, para que vuelva a por ella o la use otro.
//
// Por que hay ida y vuelta con el dueno: el inventario vive en el servidor, pero
// la municion vive SOLO en la maquina de cada jugador (Weapon no la sincroniza).
// El servidor no sabe cuantas balas llevas, asi que te las pide, tu se las dices
// y se meten en la mochila.
//
// Va en el prefab del jugador.
public class Pertenencias : NetworkBehaviour
{
    [Tooltip("Balas de reserva con las que reapareces tras gastar una vida (el cargador vuelve lleno)")]
    public float reservaAlReaparecer = 30f;

    [Tooltip("Tope de balas de reserva que puedes llevar")]
    public float reservaMaxima = 150f;

    // La mochila que acabo de soltar, esperando a que el dueno diga sus balas (solo servidor)
    private ObjetoSoltado _mochilaPendiente;

    // ---------- Servidor ----------

    // Deja en el suelo lo que lleva. 'reaparece' decide con que municion se queda:
    // la de reaparecer si gasta una vida, ninguna si queda eliminado.
    public void SoltarEnElSuelo(bool reaparece)
    {
        if (!IsServer) return;

        var catalogo = CatalogoObjetosSoltados.Instance;
        var inventario = GetComponent<Inventory>();

        // La bomba no va a la mochila: se queda en el suelo por su cuenta, para
        // que se vea y la mision sepa donde esta. Antes de exportar el inventario.
        if (MisionBomba.Instance != null) MisionBomba.Instance.SoltarSiLaLleva(OwnerClientId);

        var objetos = new List<Vector2Int>();
        if (inventario != null)
        {
            objetos = inventario.SacarAlCaer();
        }

        _mochilaPendiente = null;
        if (catalogo != null && catalogo.mochila != null)
        {
            var nombre = GetComponent<PlayerName>();
            _mochilaPendiente = catalogo.Soltar(catalogo.mochila, transform.position);
            if (_mochilaPendiente != null)
                _mochilaPendiente.PrepararMochila(OwnerClientId, nombre != null ? nombre.Name : "un compañero", objetos);
        }

        // Pedirle al dueno sus balas (y que se quede con las de reaparecer)
        EntregarMunicionClientRpc(reaparece);
    }

    [ServerRpc]
    private void InformarMunicionServerRpc(float balas, float cartuchos)
    {
        if (_mochilaPendiente != null && _mochilaPendiente.IsSpawned)
            _mochilaPendiente.AnadirMunicion(balas, cartuchos);   // si queda vacia, desaparece sola
        _mochilaPendiente = null;
    }

    // Al reiniciar la partida todos vuelven con el equipo de salida
    public void RestablecerEquipo()
    {
        if (IsServer) RestablecerMunicionClientRpc();
    }

    // ---------- Dueno ----------

    [ClientRpc]
    private void EntregarMunicionClientRpc(bool reaparece)
    {
        if (!IsOwner) return;

        float balas = 0f, cartuchos = 0f;
        foreach (var arma in GetComponentsInChildren<Weapon>(true))
        {
            // La que nunca ha sacado no la lleva: su municion no existe
            bool suya = arma.SeConserva || arma.Estrenada;
            float lleva = suya ? arma.GetCurrentAmmo() + arma.GetReserveAmmo() : 0f;
            if (arma.Municion == TipoMunicion.Cartuchos) cartuchos += lleva;
            else balas += lleva;

            // La que se queda en la mochila vendra cargada la proxima vez
            if (reaparece || !arma.SeConserva) Llenar(arma);
            else Recargar(arma, 0f, 0f);
        }

        InformarMunicionServerRpc(balas, cartuchos);
        ElegirLaQueQueda();
    }

    // Vuelve con el arma que conserva en la mano, no con el hueco que se ha quedado vacio
    private void ElegirLaQueQueda()
    {
        var inventario = GetComponent<Inventory>();
        if (inventario == null) return;
        for (int i = 0; i < inventario.hotbarSize; i++)
        {
            var item = inventario.GetItemAt(i);
            if (item == null || item.type != ItemType.Weapon || !item.seConservaAlCaer) continue;
            inventario.SelectSlot(i);
            return;
        }
    }

    private const float reservaAlEmpezar = 45f;   // la misma que trae la pistola

    [ClientRpc]
    private void RestablecerMunicionClientRpc()
    {
        if (!IsOwner) return;
        foreach (var arma in GetComponentsInChildren<Weapon>(true))
        {
            Llenar(arma);
            // Partida nueva, no una reaparicion: la pistola con toda su reserva
            if (arma.SeConserva) Recargar(arma, arma.GetCapacity(), reservaAlEmpezar);
        }
        var inventario = GetComponent<Inventory>();
        if (inventario != null) inventario.SelectSlot(0);
    }

    // Municion recogida del suelo: va al arma de su tipo, la lleves en la mano o no
    [ClientRpc]
    public void RecibirMunicionClientRpc(TipoMunicion tipo, float unidades, bool avisar = false)
    {
        if (!IsOwner) return;

        Weapon arma = null;
        foreach (var a in GetComponentsInChildren<Weapon>(true)) if (a.Municion == tipo) arma = a;
        if (arma == null) return;

        unidades = Mathf.Max(1f, Mathf.Round(unidades));
        float tope = Mathf.Round(reservaMaxima / arma.BalasPorUnidad);
        Recargar(arma, arma.GetCurrentAmmo(), Mathf.Min(tope, arma.GetReserveAmmo() + unidades));
        arma.Estrenada = true;     // lo recogido ya es suyo: si cae, va a la mochila
        if (avisar) Notifications.Show("+" + unidades + (tipo == TipoMunicion.Cartuchos ? " cartuchos de escopeta" : " balas de pistola"));
    }

    [ClientRpc]
    public void AvisarClientRpc(string mensaje)
    {
        if (IsOwner) Notifications.Show(mensaje);
    }

    private void Llenar(Weapon arma)
    {
        arma.Estrenada = false;
        Recargar(arma, arma.GetCapacity(), Mathf.Round(reservaAlReaparecer / arma.BalasPorUnidad));
    }

    // Deja cargador y reserva en esos valores y actualiza los estados que usa el
    // arma para decidir si puede disparar o recargar.
    private static void Recargar(Weapon arma, float cargador, float reserva)
    {
        arma.SetCurrentAmmo(cargador);
        arma.SetReserveAmmo(reserva);
        arma.SetIsEmpty(cargador <= 0f);
        arma.SetIsFull(cargador >= arma.GetCapacity());
        arma.SetNoAmmo(reserva <= 0f);
    }
}
