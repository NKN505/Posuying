using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

// Va en el prefab del jugador, junto a NetworkObject.
// Cada maquina recibe una copia de CADA jugador conectado; este script decide
// cual de esas copias controlas tu (la "owner") y apaga el control en las demas.
[RequireComponent(typeof(PlayerController))]
public class NetworkPlayer : NetworkBehaviour
{
    // Referencias al jugador local, para que el HUD las encuentre sin buscarlas en la escena
    public static PlayerController LocalPlayer { get; private set; }
    public static Inventory LocalInventory { get; private set; }

    // Todos los jugadores de la partida (los enemigos persiguen al mas cercano)
    public static readonly List<PlayerController> AllPlayers = new List<PlayerController>();

    public override void OnNetworkSpawn()
    {
        var controller = GetComponent<PlayerController>();

        if (controller != null && !AllPlayers.Contains(controller))
            AllPlayers.Add(controller);
        var combat = GetComponent<PlayerCombat>();
        var inventory = GetComponent<Inventory>();
        var cam = GetComponentInChildren<Camera>(true);

        // Wwise solo reproduce sonidos sobre objetos registrados: sin esto los
        // pasos (que se lanzan desde el cuerpo del jugador) no sonarian.
        if (GetComponent<AkGameObj>() == null)
            gameObject.AddComponent<AkGameObj>();

        // El arma en la mano del cuerpo entero: la que ven los demas
        if (GetComponent<ArmasVista>() == null) gameObject.AddComponent<ArmasVista>();

        if (IsOwner)
        {
            // Este es MI personaje
            LocalPlayer = controller;
            LocalInventory = inventory;

            gameObject.name = "Player (LOCAL)";

            // El oido de Wwise va en la camara de ESTE jugador. Solo en el
            // local: si los remotos tambien lo tuvieran, se oiria desde todos.
            if (cam != null && cam.GetComponent<AkAudioListener>() == null)
                cam.gameObject.AddComponent<AkAudioListener>();

            // El cursor lo gestiona NetworkUI segun este abierto el menu de red

            // Si solo ha cambiado el anfitrion, sigue donde estaba. En Arcade lo coloca
            // ModoArcade, cuando el mapa vuelve a estar hecho
            _armas = GetComponentsInChildren<Weapon>(true);
            _faltaSitio = _faltaMunicion = _antes.sesion != null && _antes.sesion == OnlineSession.IdSesion &&
                                           Time.unscaledTime - _antes.cuando < 90f;
            if (_antes.mapa != 0 || !VolverASuSitio(controller, 0)) MoveToSpawnPoint();
        }
        else
        {
            // Personaje de otro jugador: lo vemos moverse (via NetworkTransform)
            // pero no lo controlamos ni miramos por su camara.
            gameObject.name = "Player (remoto " + OwnerClientId + ")";

            // OJO: la linterna NO se desactiva. Necesita seguir corriendo para
            // mostrar la luz que enciende su dueno (lo lee de una variable de red).
            if (controller != null) controller.enabled = false;
            if (combat != null) combat.enabled = false;

            // Sus pasos: en su maquina los lanza su PlayerController, que aqui esta
            // apagado. Se deducen de como se mueve su copia.
            if (GetComponent<PasosRemotos>() == null) gameObject.AddComponent<PasosRemotos>();
            if (inventory != null) inventory.enabled = false;

            if (cam != null)
            {
                cam.enabled = false;
                // Solo puede escuchar la camara propia. Se apaga tanto el oyente de
                // Unity como el de Wwise (AkAudioListener): si el de un remoto quedara
                // encendido, Wwise mezclaria el sonido desde varias posiciones a la vez.
                // El de Wwise se busca por nombre para no atar este script a su ensamblado.
                foreach (var b in cam.GetComponents<Behaviour>())
                    if (b is AudioListener || b.GetType().Name == "AkAudioListener")
                        b.enabled = false;
            }
        }
    }

    // NGO crea al jugador en el origen: lo llevamos a un punto de spawn del mapa.
    // Con NetworkTransform en modo Owner, este movimiento se replica al resto.
    public void MoveToSpawnPoint()
    {
        if (SpawnManager.Instance == null) return;

        Transform sp = SpawnManager.Instance.GetSpawnPoint();
        if (sp == null) return;

        // Pequeno desvio para que dos jugadores no caigan exactamente encima
        Vector2 offset = Random.insideUnitCircle * 1.5f;
        Vector3 pos = sp.position + new Vector3(offset.x, 0f, offset.y);

        var cc = GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;
        transform.position = pos;
        transform.rotation = Quaternion.Euler(0f, sp.eulerAngles.y, 0f);
        if (cc != null) cc.enabled = true;
    }

    // ---------- Si cambia el anfitrion ----------
    // Todos los personajes se crean otra vez. Cada maquina recuerda como estaba el suyo (el
    // sitio, y la municion y el arma en la mano, que el servidor no las sabe) para seguir
    // igual, en vez de aparecer al principio del mapa con la municion de salida.

    private struct Estado
    {
        public string sesion;
        public long mapa;              // ModoArcade.MapaActual: 0 en Historia
        public float cuando;
        public Vector3 sitio;
        public float giro;
        public int hueco;
        public float[] cargador, reserva;
        public bool[] estrenada;
    }
    private static Estado _antes;
    private static bool _faltaSitio, _faltaMunicion;   // por devolver tras el cambio
    private Weapon[] _armas;
    private float _proximoRecuerdo;

    void LateUpdate()
    {
        if (!IsSpawned || !IsOwner || !SalaEspera.EnJuego) return;
        if (_faltaMunicion) { _faltaMunicion = false; DevolverMunicion(); }
        if (_faltaSitio || ModoArcade.SinMapa || Time.unscaledTime < _proximoRecuerdo) return;
        _proximoRecuerdo = Time.unscaledTime + 0.2f;
        Recordar();
    }

    private void Recordar()
    {
        _antes.sesion = OnlineSession.IdSesion;
        if (_antes.sesion == null) return;      // partida local: no hay cambio de anfitrion
        _antes.mapa = ModoArcade.MapaActual;
        _antes.cuando = Time.unscaledTime;
        _antes.sitio = transform.position;
        _antes.giro = transform.eulerAngles.y;
        if (LocalInventory != null) _antes.hueco = LocalInventory.SelectedIndex;

        int n = _armas.Length;
        if (_antes.cargador == null || _antes.cargador.Length != n)
        {
            _antes.cargador = new float[n];
            _antes.reserva = new float[n];
            _antes.estrenada = new bool[n];
        }
        for (int i = 0; i < n; i++)
        {
            _antes.cargador[i] = _armas[i].GetCurrentAmmo();
            _antes.reserva[i] = _armas[i].GetReserveAmmo();
            _antes.estrenada[i] = _armas[i].Estrenada;
        }
    }

    private void DevolverMunicion()
    {
        if (_antes.cargador == null || _antes.cargador.Length != _armas.Length) return;
        for (int i = 0; i < _armas.Length; i++)
        {
            Pertenencias.Recargar(_armas[i], _antes.cargador[i], _antes.reserva[i]);
            _armas[i].Estrenada = _antes.estrenada[i];
        }
        if (LocalInventory != null) LocalInventory.SelectSlot(_antes.hueco);
    }

    /// <summary>Lo devuelve a donde estaba antes del cambio de anfitrion. False si no viene de
    /// uno, o si el mapa ya no es el mismo: entonces le toca un punto de aparicion.</summary>
    public static bool VolverASuSitio(PlayerController yo, long mapa)
    {
        if (!_faltaSitio) return false;
        _faltaSitio = false;
        if (_antes.mapa != mapa) return false;
        yo.TeleportarA(_antes.sitio, _antes.giro);
        return true;
    }

    // ---------- Sonido de los disparos ----------
    // El arma solo existe "de verdad" en la maquina de su dueno. Cada disparo se
    // avisa al servidor, que lo reparte, y cada maquina lo hace sonar en la copia
    // de ese jugador.

    // Viaja que arma es (su orden entre las del jugador), para que suene la suya
    public void AvisarDisparo(ArmaDeFuego arma)
    {
        if (!IsSpawned || !IsOwner) return;
        int cual = System.Array.IndexOf(GetComponentsInChildren<ArmaDeFuego>(true), arma);
        DisparoServerRpc((byte)Mathf.Max(0, cual));
    }

    [ServerRpc(Delivery = RpcDelivery.Unreliable)]
    private void DisparoServerRpc(byte arma)
    {
        DisparoClientRpc(arma);
    }

    [ClientRpc(Delivery = RpcDelivery.Unreliable)]
    private void DisparoClientRpc(byte cual)
    {
        if (IsOwner) return;   // el mio ya ha sonado al disparar

        var armas = GetComponentsInChildren<ArmaDeFuego>(true);
        if (cual < armas.Length) armas[cual].PlayRemoteShot(gameObject);
        var vista = GetComponent<ArmasVista>();
        if (vista != null) vista.Fogonazo();
        SondaPruebas.DisparosOidos++;
    }

    // ---------- Sonido del golpe cuerpo a cuerpo ----------

    public void AvisarGolpe(bool empujon)
    {
        if (IsSpawned && IsOwner) GolpeServerRpc(empujon);
    }

    // El movimiento y el silbido salen al pulsar; el sonido del golpe, cuando llega

    public void AvisarGesto(Vector3 tajo, bool empujon)
    {
        if (IsSpawned && IsOwner) GestoServerRpc(tajo, empujon);
    }

    [ServerRpc(Delivery = RpcDelivery.Unreliable)]
    private void GestoServerRpc(Vector3 tajo, bool empujon) { GestoClientRpc(tajo, empujon); }

    [ClientRpc(Delivery = RpcDelivery.Unreliable)]
    private void GestoClientRpc(Vector3 tajo, bool empujon)
    {
        if (IsOwner) return;
        ManoMachete.EnElCuerpo(transform, tajo, empujon);
        SonidoGolpe.Lanzar(transform.position + Vector3.up * 1.4f, transform);
    }

    [ServerRpc(Delivery = RpcDelivery.Unreliable)]
    private void GolpeServerRpc(bool empujon)
    {
        GolpeClientRpc(empujon);
    }

    [ClientRpc(Delivery = RpcDelivery.Unreliable)]
    private void GolpeClientRpc(bool empujon)
    {
        if (IsOwner) return;   // el mio ya ha sonado al darlo
        SonidoGolpe.Acertar(transform.position + Vector3.up * 1.4f + transform.forward * 0.6f, empujon);
    }

    public override void OnNetworkDespawn()
    {
        var controller = GetComponent<PlayerController>();
        if (controller != null)
            AllPlayers.Remove(controller);

        if (IsOwner)
        {
            LocalPlayer = null;
            LocalInventory = null;
        }
    }
}
