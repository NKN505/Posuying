using System.Collections.Generic;
using UnityEngine;

// Escopeta recortada de dos canones.
//
// Cada disparo son varios perdigones en un cono: de cerca entran todos juntos y
// arrancan lo que pillen (el miembro con mas perdigones, si el servidor ve que ya
// no aguanta); de lejos se abren, hacen poco y solo dejan heridas.
//
// Los perdigones se suman por enemigo y se manda UN aviso de dano, no nueve.
public class Escopeta : ArmaDeFuego
{
    [Header("Perdigones")]
    [Tooltip("Perdigones de cada cartucho")]
    [SerializeField] private int perdigones = 9;
    [Tooltip("Dano de cada perdigon de cerca (la zona del cuerpo lo multiplica)")]
    [SerializeField] private float danoPorPerdigon = 65f;
    [Tooltip("Alcance maximo (m)")]
    [SerializeField] private float alcance = 30f;
    [Tooltip("Segundos entre un canon y el otro")]
    [SerializeField] private float cadencia = 0.4f;
    [SerializeField] private float reservaInicial = 6f;
    [Tooltip("Balas de pistola que vale un cartucho: de ahi salen el tope y la reserva al reaparecer")]
    [SerializeField] private float balasPorCartucho = 5f;

    [Header("Arrancar miembros")]
    [Tooltip("Hasta aqui (m) arranca con toda su fuerza")]
    [SerializeField] private float desgarroPleno = 4f;
    [Tooltip("A partir de aqui (m) ya no arranca nada, solo hiere")]
    [SerializeField] private float desgarroNulo = 9f;
    [Tooltip("Dano al miembro respecto al dano del perdigon")]
    [SerializeField] private float fuerzaDesgarro = 1.3f;

    [Header("Abrir al recargar")]
    [SerializeField] private Transform canones;
    [SerializeField] private float gradosAbierta = 42f;
    [Tooltip("Los dos cartuchos que se ven en la recamara")]
    [SerializeField] private GameObject[] cartuchos;

    [Header("Sonido")]
    [Tooltip("Play_Escopeta_Sacar")]
    [SerializeField] private AK.Wwise.Event sacarEvent;

    public override float BalasPorUnidad => balasPorCartucho;
    public override TipoMunicion Municion => TipoMunicion.Cartuchos;
    public override float FuerzaRetroceso => 2.4f;

    private Quaternion _cerrada = Quaternion.identity;
    private float _recarga = -1f;       // segundos de recarga, -1 si no recarga
    private bool _expulsados;

    protected override void Awake()
    {
        base.Awake();

        SetCapacity(2f);
        SetCurrentAmmo(2f);
        SetReserveAmmo(reservaInicial);
        SetDamage(danoPorPerdigon);
        SetCadency(cadencia);
        SetScope(alcance);
        SetIsEmpty(false);
        SetIsFull(true);
        SetNoAmmo(reservaInicial <= 0f);

        if (canones != null) _cerrada = canones.localRotation;
    }

    public override void Sacar(float segundos)
    {
        base.Sacar(segundos);
        PostWithEnvironment(sacarEvent, gameObject, GetRoom(transform.position));
    }

    public override void Fire()
    {
        if (GetIsShooting() || GetIsReloading() || GetIsSwitchingWeapon()) return;

        if (ModoTwitch.Dura(EventoTwitch.Atasco))   // atascada por el chat
        {
            PostWithEnvironment(dryFireEvent, gameObject, GetRoom(transform.position));
            return;
        }

        if (GetCurrentAmmo() <= 0f)
        {
            SetIsEmpty(true);
            SetIsFull(false);
            PostWithEnvironment(dryFireEvent, gameObject, GetRoom(transform.position));
            return;
        }

        SetIsShooting(true);
        SetCurrentAmmo(GetCurrentAmmo() - 1f);
        SetIsEmpty(GetCurrentAmmo() <= 0f);
        SetIsFull(false);
        SetNoAmmo(GetReserveAmmo() <= 0f);
        MakeShotNoise();

        Perdigonada();

        PlayShootAnimation();
        SpawnMuzzleFlash();
        FlashMuzzleLight();
        PostWithEnvironment(shotEvent, gameObject, GetRoom(transform.position));
        AvisarDisparo();

        CancelInvoke(nameof(StopShooting));
        Invoke(nameof(StopShooting), GetCadency());
    }

    // ---------- Perdigones ----------

    private class Blanco
    {
        public EnemyBehaviour enemigo;
        public RaycastHit primero;
        public readonly List<Vector3> direcciones = new List<Vector3>();
        public float dano, distancia;
        public Vector3 puntos, direccion;               // sumas ponderadas por el dano
        public ZonaCuerpo zona;
        public float mejorDano;
    }

    private void Perdigonada()
    {
        // El cono se mira una vez: el primer perdigon ya lo abre para el siguiente tiro
        float cono = GetCurrentSpread();
        var blancos = new List<Blanco>();
        for (int i = 0; i < perdigones; i++)
        {
            if (!ShootRay(cono, out RaycastHit hit, out Vector3 dir)) continue;
            var enemigo = hit.collider.GetComponentInParent<EnemyBehaviour>();
            if (enemigo == null || enemigo.IsDead) continue;

            var b = blancos.Find(x => x.enemigo == enemigo);
            if (b == null) blancos.Add(b = new Blanco { enemigo = enemigo, primero = hit });

            ZonaCuerpo zona = ZonasCuerpo.Clasificar(enemigo, hit, dir, out Vector3 punto);
            float dano = GetDamage() * GetDamageMultiplier(hit.distance) * ZonasCuerpo.Multiplicador(zona);
            b.direcciones.Add(dir);
            b.dano += dano;
            b.distancia = Mathf.Max(b.distancia, hit.distance);
            b.puntos += punto * dano;
            b.direccion += dir * dano;
            if (dano > b.mejorDano) { b.mejorDano = dano; b.zona = zona; }
        }

        foreach (var b in blancos) Impactar(b);
    }

    private void Impactar(Blanco b)
    {
        Vector3 origen = GetPlayerCamera().transform.position;
        Vector3 punto = b.puntos / b.dano;
        Vector3 dir = b.direccion.normalized;

        // Donde da cada perdigon en la piel: deja la marca y dice que miembro es
        var toques = b.enemigo.MarcarHeridas(origen, b.direcciones.ToArray(), b.distancia);

        var piezas = new List<byte>();
        var danos = new List<float>();
        foreach (var t in toques)
        {
            if (t.pieza < 0) continue;
            float fuerza = GetDamage() * fuerzaDesgarro *
                           Mathf.InverseLerp(desgarroNulo, desgarroPleno, Vector3.Distance(origen, t.punto));
            if (fuerza <= 0f) continue;
            int k = piezas.IndexOf((byte)t.pieza);
            if (k < 0) { piezas.Add((byte)t.pieza); danos.Add(fuerza); }
            else danos[k] += fuerza;
        }

        bool mata = b.enemigo.GetHealth() - b.dano <= 0f;
        FeedbackCombate.Impacto(punto, b.dano, mata, b.zona);
        PlayHitSounds(b.primero, b.enemigo, true);
        b.enemigo.RequestDamagePerdigones(b.dano, punto, dir, piezas.ToArray(), danos.ToArray());
    }

    // ---------- Abrir, sacar los cartuchos, cerrar ----------

    protected override void LateUpdate()
    {
        base.LateUpdate();
        if (canones == null) return;

        if (GetIsReloading())
        {
            if (_recarga < 0f) { _recarga = 0f; _expulsados = false; }
            _recarga += Time.deltaTime;
        }
        else _recarga = -1f;

        float t = _recarga < 0f ? 1f : _recarga / Mathf.Max(0.1f, GetReloadDuration());
        float abierta = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.05f, 0.2f, t)) *
                        (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.82f, 0.92f, t)));
        canones.localRotation = _cerrada * Quaternion.Euler(gradosAbierta * abierta, 0f, 0f);

        if (_recarga >= 0f && t > 0.2f && !_expulsados)
        {
            _expulsados = true;
            // Solo saltan los gastados
            int gastados = Mathf.RoundToInt(GetCapacity() - GetCurrentAmmo());
            for (int i = 0; i < cartuchos.Length && i < gastados; i++) Expulsar(cartuchos[i]);
        }
        // Entre que saltan y entran los nuevos, la recamara se ve vacia
        bool vacia = _recarga >= 0f && t > 0.2f && t < 0.55f;
        foreach (var c in cartuchos) if (c != null && c.activeSelf == vacia) c.SetActive(!vacia);
    }

    private void Expulsar(GameObject cartucho)
    {
        if (cartucho == null) return;
        var suelto = Instantiate(cartucho, cartucho.transform.position, cartucho.transform.rotation);
        suelto.transform.localScale = cartucho.transform.lossyScale;
        suelto.layer = 0;       // en el mundo, no con las manos
        var caja = suelto.AddComponent<BoxCollider>();
        caja.excludeLayers = LayerMask.GetMask("Player");
        foreach (var c in GetComponentInParent<PlayerController>().GetComponents<Collider>()) Physics.IgnoreCollision(caja, c);
        var rb = suelto.AddComponent<Rigidbody>();
        rb.mass = 0.04f;
        rb.linearVelocity = -canones.forward * Random.Range(0.8f, 1.4f) + Vector3.up * Random.Range(1f, 1.6f) +
                            transform.right * Random.Range(-0.4f, 0.4f);
        rb.angularVelocity = Random.insideUnitSphere * 12f;
        Destroy(suelto, 8f);
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        _recarga = -1f;
        if (canones != null) canones.localRotation = _cerrada;
        if (cartuchos != null) foreach (var c in cartuchos) if (c != null) c.SetActive(true);
    }
}
