using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

// Los nuevos, al final: el numero se guarda en los prefabs y en el cambio de anfitrion
public enum TipoSoltado { Municion, Botiquin, Mochila, Cartuchos }

// Algo que ha quedado tirado en el suelo y se recoge pasando por encima:
//   - Municion y Cartuchos: reserva para la pistola o para la escopeta, lleves la
//     que lleves en la mano.
//   - Botiquin: vida. Si la tienes al maximo se queda en el suelo para otro.
//   - Mochila: lo que llevaba un jugador al caer (inventario y municion).
//
// A diferencia de HealPickup/ItemPickup, estos se CREAN durante la partida
// (los suelta un enemigo o un jugador), asi que si se destruyen al recogerlos.
//
// Necesita en el prefab: NetworkObject y un Collider con IsTrigger, en la capa
// Ignore Raycast para que no pare disparos ni lineas de vision.
public class ObjetoSoltado : NetworkBehaviour
{
    public TipoSoltado tipo = TipoSoltado.Municion;

    [Tooltip("Balas (municion) o puntos de vida (botiquin). En la mochila no se usa.")]
    public float cantidad = 15f;

    [Tooltip("Botiquin: cuantos botiquines hay aqui (se guardan en el inventario)")]
    public int unidades = 1;

    [Tooltip("Segundos hasta que desaparece si nadie lo coge (0 = nunca)")]
    public float segundosDeVida = 90f;

    [Tooltip("Segundos desde que aparece hasta que se puede recoger. Sin esto, lo que suelta " +
             "un zombi que muere pegado a ti se recogia al instante y nunca llegabas a verlo.")]
    public float segundosAntesDeRecoger = 0.6f;

    [Header("Aspecto")]
    [Tooltip("Hijo con el modelo: gira y flota para que se vea desde lejos")]
    public Transform visual;
    public float velocidadGiro = 90f;
    public float alturaFlote = 0.08f;

    // Cuando es UN solo objeto soltado a proposito (una llave, un arma), en vez de
    // la mochila se ve ese objeto. Viaja su numero de catalogo; -1 = mochila normal.
    private readonly NetworkVariable<int> netObjetoVisible = new NetworkVariable<int>(
        -1, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    // ---- Solo servidor: contenido de una mochila ----
    private readonly List<Vector2Int> _objetos = new List<Vector2Int>();   // (id, cantidad)
    private float _municionMochila, _cartuchosMochila;
    private ulong _dueno;
    private float _duenoPuedeCogerDesde;
    private string _nombreDueno = "";

    private float _nacio;
    private Vector3 _visualBase;

    public override void OnNetworkSpawn()
    {
        _nacio = Time.time;
        if (visual != null) _visualBase = visual.localPosition;

        netObjetoVisible.OnValueChanged += AlCambiarAspecto;
        AplicarAspecto(netObjetoVisible.Value);
    }

    public override void OnNetworkDespawn()
    {
        netObjetoVisible.OnValueChanged -= AlCambiarAspecto;
    }

    private void AlCambiarAspecto(int antes, int ahora) => AplicarAspecto(ahora);

    // Cambia la mochila por el modelo del objeto, en todas las maquinas
    private void AplicarAspecto(int idObjeto)
    {
        if (idObjeto < 0 || visual == null) return;

        var catalogo = CatalogoObjetosSoltados.Instance;
        ItemData item = catalogo != null && catalogo.database != null ? catalogo.database.GetItem(idObjeto) : null;
        if (item == null || item.modeloSuelo == null) return;

        foreach (var r in visual.GetComponentsInChildren<Renderer>(true)) r.enabled = false;

        // La luz que lo senala, del color del objeto (cada llave tiene el suyo)
        if (item.colorLuzSuelo.a > 0f)
            foreach (var luz in GetComponentsInChildren<Light>(true))
                luz.color = new Color(item.colorLuzSuelo.r, item.colorLuzSuelo.g, item.colorLuzSuelo.b, 1f);

        var modelo = Instantiate(item.modeloSuelo, visual);
        modelo.name = "Modelo_" + item.itemName;
        modelo.transform.localPosition = Vector3.zero;
        modelo.transform.localRotation = Quaternion.Euler(item.rotacionSuelo);

        // Solo interesa su aspecto: fuera scripts, fisicas y colisiones
        foreach (var b in modelo.GetComponentsInChildren<Behaviour>(true)) if (!(b is Light)) b.enabled = false;
        foreach (var c in modelo.GetComponentsInChildren<Collider>(true)) c.enabled = false;
        foreach (var rb in modelo.GetComponentsInChildren<Rigidbody>(true)) rb.isKinematic = true;
        foreach (var t in modelo.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = gameObject.layer;

        if (item.materialSuelo != null)
            foreach (var r in modelo.GetComponentsInChildren<Renderer>())
            {
                var mats = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < mats.Length; i++) mats[i] = item.materialSuelo;
                r.sharedMaterials = mats;
            }

        // Cada modelo viene a su escala: se ajusta para que su lado mas largo mida lo indicado
        var renderers = modelo.GetComponentsInChildren<Renderer>();
        if (renderers.Length > 0)
        {
            Bounds caja = renderers[0].bounds;
            foreach (var r in renderers) caja.Encapsulate(r.bounds);
            float largo = Mathf.Max(caja.size.x, caja.size.y, caja.size.z);
            if (largo > 0.0001f) modelo.transform.localScale *= Mathf.Max(0.05f, item.tamanoSuelo) / largo;

            // Y se centra sobre el punto donde estaba la mochila
            caja = renderers[0].bounds;
            foreach (var r in renderers) caja.Encapsulate(r.bounds);
            modelo.transform.position += visual.position - caja.center;
        }
    }

    void Update()
    {
        // Aspecto: en todas las maquinas, no viaja por red
        if (visual != null)
        {
            visual.Rotate(0f, velocidadGiro * Time.deltaTime, 0f, Space.World);
            visual.localPosition = _visualBase + Vector3.up * (Mathf.Sin(Time.time * 2f) * alturaFlote);
        }

        if (IsServer && IsSpawned && segundosDeVida > 0f && Time.time - _nacio > segundosDeVida && !LlevaAlgoUnico)
            Retirar();
    }

    // ---------- Mochila (servidor) ----------

    public void PrepararMochila(ulong dueno, string nombreDueno, List<Vector2Int> objetos)
    {
        if (!IsServer) return;
        _dueno = dueno;
        _nombreDueno = nombreDueno;
        // El propio jugador cae encima de su mochila; que no la recoja sin querer
        // antes de que le teletransporte el respawn.
        _duenoPuedeCogerDesde = Time.time + 3f;
        _objetos.Clear();
        foreach (var o in objetos)
            if (o.x >= 0 && o.y > 0) _objetos.Add(o);
    }

    /// <summary>Un solo objeto soltado a proposito: se vera como ese objeto y no como una mochila.</summary>
    public void MostrarComoObjeto(int idObjeto)
    {
        if (IsServer) netObjetoVisible.Value = idObjeto;
    }

    // Para lo que suelta un jugador a proposito desde el inventario
    public void BloquearPara(ulong dueno, float segundos)
    {
        if (!IsServer) return;
        _dueno = dueno;
        _duenoPuedeCogerDesde = Time.time + segundos;
    }

    public void AnadirMunicion(float balas, float cartuchos)
    {
        if (!IsServer) return;
        _municionMochila += Mathf.Max(0f, balas);
        _cartuchosMochila += Mathf.Max(0f, cartuchos);
        if (EstaVacia) Retirar();
    }

    // Una llave, una tarjeta o un arma no se borran por tiempo: podria ser la unica
    private bool LlevaAlgoUnico
    {
        get
        {
            var catalogo = CatalogoObjetosSoltados.Instance;
            if (_objetos.Count == 0 || catalogo == null || catalogo.database == null) return false;
            foreach (var o in _objetos)
            {
                var item = catalogo.database.GetItem(o.x);
                if (item != null && item.type != ItemType.Consumable) return true;
            }
            return false;
        }
    }

    // ---------- Cambio de anfitrion ----------

    /// <summary>True si lleva dentro ese objeto del catalogo. Solo servidor.</summary>
    public bool Lleva(int idObjeto) => _objetos.Exists(o => o.x == idObjeto && o.y > 0);

    public WorldState.SueloState Guardar() => new WorldState.SueloState
    {
        tipo = (int)tipo, posicion = transform.position, cantidad = cantidad, unidades = unidades,
        municion = _municionMochila, cartuchos = _cartuchosMochila, visible = netObjetoVisible.Value, nombre = _nombreDueno ?? "",
        fijo = segundosDeVida <= 0f,
        objetos = new List<Vector2Int>(_objetos)
    };

    public void Restaurar(WorldState.SueloState s)
    {
        if (!IsServer) return;
        cantidad = s.cantidad;
        unidades = s.unidades;
        if (s.fijo) segundosDeVida = 0f;
        _dueno = ulong.MaxValue;       // los numeros de cliente ya son otros
        _nombreDueno = s.nombre;
        _municionMochila = s.municion;
        _cartuchosMochila = s.cartuchos;
        _objetos.Clear();
        _objetos.AddRange(s.objetos);
        netObjetoVisible.Value = s.visible;
    }

    private bool EstaVacia => _objetos.Count == 0 && _municionMochila <= 0f && _cartuchosMochila <= 0f;

    // ---------- Recogida (servidor) ----------

    // Stay y no Enter: si caes encima mientras no puedes cogerlo (abatido, o tu
    // propia mochila recien soltada), al poder hacerlo se recoge sin salir y volver a entrar.
    void OnTriggerStay(Collider other)
    {
        if (!IsServer || !IsSpawned) return;
        if (Time.time - _nacio < segundosAntesDeRecoger) return;

        // Solo jugadores de verdad: los NPC tambien llevan el tag Player
        var jugador = other.GetComponentInParent<NetworkPlayer>();
        if (jugador == null) return;

        var estado = jugador.GetComponent<PlayerDownedState>();
        if (estado != null && !estado.CanAct) return;

        var pertenencias = jugador.GetComponent<Pertenencias>();

        // Quien acaba de soltar algo no lo recoge al instante: lo tiene a los pies
        if (jugador.OwnerClientId == _dueno && Time.time < _duenoPuedeCogerDesde) return;

        switch (tipo)
        {
            case TipoSoltado.Municion:
            case TipoSoltado.Cartuchos:
                if (pertenencias == null) return;
                pertenencias.RecibirMunicionClientRpc(
                    tipo == TipoSoltado.Cartuchos ? TipoMunicion.Cartuchos : TipoMunicion.Balas, cantidad, true);
                Retirar();
                break;

            case TipoSoltado.Botiquin:
                // Al inventario: se usa cuando haga falta, no al pisarlo
                var catalogo = CatalogoObjetosSoltados.Instance;
                var inventario = jugador.GetComponent<Inventory>();
                if (catalogo != null && catalogo.itemBotiquin != null && inventario != null)
                {
                    int sobran = inventario.AddItem(catalogo.itemBotiquin, Mathf.Max(1, unidades));
                    if (sobran >= Mathf.Max(1, unidades))   // no le cabe: se queda para otro
                    {
                        inventario.AvisarLleno("el botiquín");
                        return;
                    }

                    if (pertenencias != null)
                        pertenencias.AvisarClientRpc("Botiquín guardado");
                    unidades = sobran;
                    if (sobran <= 0) Retirar();
                    break;
                }

                // Sin inventario configurado: cura al momento, como antes
                var personaje = jugador.GetComponent<Character>();
                if (personaje == null || personaje.GetHealth() >= personaje.GetMaxHealth()) return;
                personaje.Heal(cantidad);
                if (pertenencias != null) pertenencias.AvisarClientRpc("+" + Mathf.RoundToInt(cantidad) + " de vida");
                Retirar();
                break;

            case TipoSoltado.Mochila:
                RecogerMochila(jugador, pertenencias);
                break;
        }
    }

    private void RecogerMochila(NetworkPlayer jugador, Pertenencias pertenencias)
    {
        var inventario = jugador.GetComponent<Inventory>();
        int objetosCogidos = 0;
        ItemData noCabe = null;

        if (inventario != null && inventario.database != null)
        {
            for (int i = _objetos.Count - 1; i >= 0; i--)
            {
                var item = inventario.database.GetItem(_objetos[i].x);
                if (item == null) { _objetos.RemoveAt(i); continue; }

                int sobran = inventario.AddItem(item, _objetos[i].y);
                objetosCogidos += _objetos[i].y - sobran;
                if (sobran <= 0) _objetos.RemoveAt(i);
                else
                {
                    _objetos[i] = new Vector2Int(_objetos[i].x, sobran);   // lo que no cabe se queda
                    noCabe = item;
                }
            }
        }

        if (noCabe != null) inventario.AvisarNoCoge(noCabe);

        float balas = _municionMochila;
        float cartuchos = _cartuchosMochila;
        if (pertenencias != null)
        {
            if (balas > 0f) pertenencias.RecibirMunicionClientRpc(TipoMunicion.Balas, balas);
            if (cartuchos > 0f) pertenencias.RecibirMunicionClientRpc(TipoMunicion.Cartuchos, cartuchos);
            _municionMochila = _cartuchosMochila = 0f;
        }

        if (pertenencias != null && (objetosCogidos > 0 || balas > 0f || cartuchos > 0f))
        {
            if (netObjetoVisible.Value >= 0 && inventario != null && inventario.database != null &&
                inventario.database.GetItem(netObjetoVisible.Value) != null)
            {
                // Era un objeto suelto, no una mochila: se dice cual
                pertenencias.AvisarClientRpc("Recoges: " + inventario.database.GetItem(netObjetoVisible.Value).itemName);
            }
            else
            {
                string de = jugador.OwnerClientId == _dueno ? "tu mochila" : "la mochila de " + _nombreDueno;
                pertenencias.AvisarClientRpc("Recoges " + de + ": " + objetosCogidos + " objeto(s), " +
                                             Mathf.RoundToInt(balas) + " balas" +
                                             (cartuchos > 0f ? ", " + Mathf.RoundToInt(cartuchos) + " cartuchos" : ""));
            }
        }

        if (EstaVacia) Retirar();
    }

    private void Retirar()
    {
        if (IsServer && NetworkObject != null && NetworkObject.IsSpawned)
            NetworkObject.Despawn(true);
    }
}
