using UnityEngine;

public class PlayerCombat : MonoBehaviour
{
    [Header("Melee")]
    public float meleeDamage = 50f;
    public float meleeRange = 2f;
    public float meleeCooldown = 0.6f;
    [Tooltip("Radio del barrido del golpe: mas grande = mas facil acertar")]
    public float meleeRadius = 0.45f;
    [Tooltip("Estamina que gasta cada golpe")]
    public float meleeStamina = 12f;

    [Header("Disparo")]
    public float shootDamage = 30f;
    public float shootRange = 50f;
    public float shootCooldown = 0.3f;

    [Tooltip("Camara de ESTE jugador. Si se deja vacia se busca entre sus hijos.")]
    public Camera playerCamera;

    private float _meleeTimer = 0f;
    private float _shootTimer = 0f;
    private Camera _cam;
    private PlayerNoise _ruido;
    private PlayerDownedState _abatido;
    private Weapon _arma;

    void Start()
    {
        // Su propia camara, no Camera.main (que en red puede ser la de otro jugador)
        _cam = playerCamera != null ? playerCamera : GetComponentInChildren<Camera>(true);
        _ruido = GetComponent<PlayerNoise>();
        _abatido = GetComponent<PlayerDownedState>();
    }

    void Update()
    {
        // Con una ventana abierta, los clics son para la interfaz (no disparar)
        if (UIState.BlocksGameplay) return;

        MedirGiro();

        if (_meleeTimer > 0f) _meleeTimer -= Time.deltaTime;
        if (_shootTimer > 0f) _shootTimer -= Time.deltaTime;

        // Abatido o fuera de combate no se pelea
        if (_abatido != null && !_abatido.CanAct) return;

        // Golpe cuerpo a cuerpo con su propia tecla: vale con el arma en la mano
        // (un culatazo) y es lo que queda cuando se acaban las balas.
        if (Controles.Pulsado(Accion.Golpe) && _meleeTimer <= 0f)
        {
            MeleeAttack();
            return;
        }

        // Con un arma en la mano, el raton es del arma (Fire = clic izquierdo,
        // Aim = clic derecho). Antes este script actuaba a la vez: cada disparo
        // daba tambien un golpe de mele y apuntar lanzaba un disparo invisible.
        if (TieneArmaActiva()) return;

        // En movil cada toque es tambien un clic: aqui no valen los botones del raton
        if (ControlesTactiles.Activos) return;

        if (Input.GetMouseButtonDown(0) && _meleeTimer <= 0f)
            MeleeAttack();

        if (Input.GetMouseButtonDown(1) && _shootTimer <= 0f)
            Shoot();
    }

    // Mismo criterio que PlayerController: el arma activa es la que esta
    // encendida en la jerarquia, y solo se busca cuando la anterior se apaga.
    private bool TieneArmaActiva()
    {
        if (_arma == null || !_arma.isActiveAndEnabled)
            _arma = GetComponentInChildren<Weapon>(false);

        return _arma != null && _arma.isActiveAndEnabled;
    }

    void MeleeAttack()
    {
        _meleeTimer = meleeCooldown;

        // Un golpe suena poco, pero suena
        if (_ruido != null) _ruido.MakeMelee();

        // Cansa: sin aliento el golpe sale igual, pero mas flojo
        var yo = GetComponent<Character>();
        bool conFuerza = yo == null || yo.ConsumeStamina(meleeStamina);

        Vector3 tajo = DireccionTajo();     // en el espacio de la camara
        EmpujarArma(tajo);
        MacheteVista.Tajo(_cam, tajo);

        // Un barrido ancho y no un rayo fino: a un zombi encima se le da aunque
        // no este justo en el centro de la pantalla. Se golpea al mas cercano.
        Vector3 origen = _cam.transform.position, hacia = _cam.transform.forward;
        var golpes = Physics.SphereCastAll(origen - hacia * 0.3f, meleeRadius, hacia, meleeRange + 0.3f,
                                           Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        EnemyBehaviour objetivo = null;
        RaycastHit mejor = default;
        foreach (var g in golpes)
        {
            EnemyBehaviour e = g.collider.GetComponentInParent<EnemyBehaviour>();
            if (e == null || e.IsDead) continue;
            if (objetivo == null || g.distance < mejor.distance) { objetivo = e; mejor = g; }
        }
        // Suena siempre el silbido; el golpe seco, solo si da. Y lo oyen los demas.
        SonidoGolpe.Sonar(origen, objetivo != null, true);
        var red = GetComponent<NetworkPlayer>();
        if (red != null) red.AvisarGolpe(objetivo != null);

        if (objetivo == null) return;

        // SphereCast da punto (0,0,0) si ya estaba dentro al empezar
        Vector3 punto = mejor.point.sqrMagnitude > 0.001f ? mejor.point : objetivo.transform.position + Vector3.up * 0.3f;
        float dano = meleeDamage * (conFuerza ? 1f : 0.5f);

        bool mata = objetivo.GetHealth() - dano <= 0f;
        FeedbackCombate.Impacto(punto, dano, mata);

        // El dano lo aplica el servidor (RequestDamage se encarga de pedirlo).
        // Se le pasa por donde entro el golpe y hacia donde iba: es lo que
        // usa el ragdoll para torcer el cuerpo por el sitio correcto.
        // Se mira que miembro se lleva el tajo: el servidor decide si se corta.
        Vector3 barrido = _cam.transform.TransformDirection(tajo);
        float calidad;
        int pieza = Desmembrable.De(objetivo).ElegirPieza(origen, hacia, barrido, meleeRange + 0.6f, out calidad);
        if (pieza >= 0) objetivo.RequestDamageConCorte(dano, punto, (hacia + barrido).normalized, pieza, calidad);
        else objetivo.RequestDamage(dano, punto, hacia);
    }

    // ---------- Direccion del tajo ----------
    // El machete va hacia donde se este girando la vista: un tiron de raton hacia
    // abajo es un tajo de arriba abajo. Con la vista quieta alterna derecha e
    // izquierda. Se mide el giro de la camara y no el raton: vale igual con
    // mando y en pantalla tactil.
    private Vector2 _giroVista;         // grados por segundo: x derecha, y arriba
    private Quaternion _vistaAnterior;
    private bool _hayVista, _tajoDeVuelta;
    private const float GiroMinimo = 70f;

    private void MedirGiro()
    {
        if (_cam == null || Time.deltaTime <= 0f) return;
        Quaternion ahora = _cam.transform.rotation;
        if (_hayVista)
        {
            Vector3 d = Quaternion.Inverse(_vistaAnterior) * (ahora * Vector3.forward);
            var giro = new Vector2(Mathf.Atan2(d.x, d.z), Mathf.Asin(Mathf.Clamp(d.y, -1f, 1f))) * Mathf.Rad2Deg / Time.deltaTime;
            _giroVista = Vector2.Lerp(_giroVista, giro, 1f - Mathf.Exp(-Time.deltaTime / 0.06f));
        }
        _vistaAnterior = ahora;
        _hayVista = true;
    }

    private Vector3 DireccionTajo()
    {
        if (_giroVista.magnitude > GiroMinimo)
        {
            Vector2 g = _giroVista.normalized;
            _tajoDeVuelta = g.x < 0f;       // el siguiente vuelve por donde ha venido
            return new Vector3(g.x, g.y, 0f);
        }
        _tajoDeVuelta = !_tajoDeVuelta;
        return new Vector3(_tajoDeVuelta ? -1f : 1f, -0.2f, 0f).normalized;
    }

    // No hay animacion de golpe para los brazos: se le da un empujon al soporte
    // del arma hacia delante y el propio Weapon lo devuelve suavemente a su sitio.
    private Transform _soporteArma;

    private void EmpujarArma(Vector3 tajo)
    {
        if (_soporteArma == null && _cam != null) _soporteArma = _cam.transform.Find("Weapon Holder");
        if (_soporteArma == null) return;

        // El arma se aparta para dejar sitio al machete
        _soporteArma.localPosition += new Vector3(-0.08f, -0.16f, 0.02f);
        _soporteArma.localRotation *= Quaternion.Euler(18f - tajo.y * 8f, -tajo.x * 10f, 10f);
    }

    void Shoot()
    {
        _shootTimer = shootCooldown;

        // Lo más ruidoso que puede hacer el jugador, con diferencia
        if (_ruido != null) _ruido.MakeShot();

        RaycastHit hit;
        if (Physics.Raycast(_cam.transform.position, _cam.transform.forward, out hit, shootRange))
        {
            EnemyBehaviour enemy = hit.collider.GetComponentInParent<EnemyBehaviour>();
            if (enemy != null)
            {
                enemy.RequestDamage(shootDamage, hit.point, _cam.transform.forward);
                Debug.Log("Disparo a " + hit.collider.name);
            }
        }
    }
}
