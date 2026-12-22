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

    [Header("Empujon")]
    [Tooltip("Con un enemigo a menos de esto (m, hasta su cuerpo) se le empuja en vez de cortarle")]
    public float distanciaEmpujon = 0.75f;
    [Tooltip("Al empujar tambien salen los que esten delante hasta esta distancia")]
    public float alcanceEmpujon = 1.2f;
    [Tooltip("Metros que salen hacia atras")]
    public float fuerzaEmpujon = 1.3f;
    [Tooltip("Segundos que se quedan aturdidos: tiene que dar tiempo a rematar con el machete")]
    public float aturdimiento = 1.1f;
    public float danoEmpujon = 5f;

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
        SonidoGolpe.Preparar();
    }

    void Update()
    {
        // Con una ventana abierta, los clics son para la interfaz (no disparar)
        if (UIState.BlocksGameplay) { _corteEn = 0f; return; }

        MedirGiro();

        if (_meleeTimer > 0f) _meleeTimer -= Time.deltaTime;
        if (_shootTimer > 0f) _shootTimer -= Time.deltaTime;

        // Abatido o fuera de combate no se pelea
        if (_abatido != null && !_abatido.CanAct) { _corteEn = 0f; return; }

        // El dano llega cuando la hoja pasa por delante, no al pulsar
        if (_corteEn > 0f)
        {
            _corteEn -= Time.deltaTime;
            if (_corteEn <= 0f) { if (_empujando) Empujar(); else Cortar(); }
        }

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

        _conFuerza = conFuerza;

        // Pegado no hay sitio para el tajo: se le aparta, y al siguiente se corta
        _empujando = HayQueEmpujar();
        if (_empujando)
        {
            _corteEn = ManoMachete.MomentoDelEmpujon;
            ManoMachete.Empujon(_cam);
            AvisarGesto();
            return;
        }
        _tajo = DireccionTajo();
        _corteEn = ManoMachete.MomentoDelCorte;
        ManoMachete.Tajo(_cam, _tajo);
        if (Vista != null) Vista.OnMelee(_tajo, -0.35f);
        AvisarGesto();
    }

    private PlayerCameraMotion _vista;
    private PlayerCameraMotion Vista
    {
        get { if (_vista == null && _cam != null) _vista = _cam.GetComponent<PlayerCameraMotion>(); return _vista; }
    }

    // Para que los demas vean el movimiento en su copia de este jugador
    private void AvisarGesto()
    {
        // El silbido, al lanzar el brazo; el golpe, cuando llega (SonarGolpe)
        SonidoGolpe.Lanzar(PuntoSonido(), _cam.transform);
        var red = GetComponent<NetworkPlayer>();
        if (red != null) red.AvisarGesto(_empujando ? Vector3.right : _tajo, _empujando);
    }

    private float _corteEn;         // segundos que faltan para que corte; 0 = no hay golpe
    private Vector3 _tajo;          // en el espacio de la camara
    private bool _conFuerza, _empujando;

    // ---------- A quien se llega ----------
    // Se mide contra la capsula de cada enemigo y no con fisica: asi cuenta tambien
    // el que esta encima de uno, que era justo al que no se le daba.

    /// <summary>Metros en horizontal hasta su cuerpo (0 o menos: tocandose) y si queda delante.</summary>
    private float Separacion(EnemyBehaviour e, out bool delante)
    {
        Vector3 hacia = e.transform.position - transform.position;
        float alto = Mathf.Abs(hacia.y);
        hacia.y = 0f;
        float d = hacia.magnitude;
        Vector3 frente = _cam.transform.forward;
        frente.y = 0f;
        float separacion = d - Radio(e);
        // A los que ya estan tocando tambien se les alcanza por los lados
        float arco = separacion < 0.4f ? -0.2f : 0.35f;
        delante = alto < 2.2f && (d < 0.35f || Vector3.Dot(hacia / d, frente.normalized) > arco);
        return separacion;
    }

    private static float Radio(EnemyBehaviour e)
    {
        var cuerpo = e.GetComponent<CharacterController>();
        return cuerpo != null ? cuerpo.radius : 0.5f;
    }

    private bool HayQueEmpujar()
    {
        foreach (var e in EnemyBehaviour.All)
        {
            if (e == null || e.IsDead || !e.SePuedeEmpujar || e.Aturdido) continue;
            bool delante;
            if (Separacion(e, out delante) < distanciaEmpujon && delante) return true;
        }
        return false;
    }

    private void Empujar()
    {
        Vector3 frente = _cam.transform.forward;
        frente.y = 0f;
        frente.Normalize();
        float fuerza = _conFuerza ? 1f : 0.6f;      // sin aliento, menos
        bool alguno = false;

        // Copia: el dano puede matar a alguno y sacarlo de la lista
        foreach (var e in EnemyBehaviour.All.ToArray())
        {
            if (e == null || e.IsDead || !e.SePuedeEmpujar) continue;
            bool delante;
            if (Separacion(e, out delante) > alcanceEmpujon || !delante) continue;

            alguno = true;
            Vector3 hacia = e.transform.position - transform.position;
            hacia.y = 0f;
            Vector3 dir = (hacia.normalized + frente).normalized;       // se abren en abanico
            Vector3 punto = e.transform.position - dir * Radio(e) + Vector3.up * 0.3f;
            e.RequestEmpujon(dir, fuerzaEmpujon * fuerza, aturdimiento * fuerza);
            e.RequestDamage(danoEmpujon, punto, dir);
        }
        SonarGolpe(alguno, true);
        if (Vista != null) Vista.OnShove(alguno);
        if (alguno) ManoMachete.Clavar(_cam, false);
    }

    private void SonarGolpe(bool acierta, bool empujon)
    {
        if (!acierta) return;
        SonidoGolpe.Acertar(PuntoSonido(), empujon);
        var red = GetComponent<NetworkPlayer>();
        if (red != null) red.AvisarGolpe(empujon);
    }

    // Un poco por delante de la vista, donde pasa la hoja
    private Vector3 PuntoSonido() => _cam.transform.position + _cam.transform.forward * 0.6f;

    // El enemigo al que da el tajo: el que toque la linea de la vista, y si no, el que
    // este pegado delante. El mas cercano de todos.
    private EnemyBehaviour BuscarObjetivo(Vector3 origen, Vector3 hacia, out Vector3 punto)
    {
        EnemyBehaviour mejor = null;
        float notaMejor = float.MaxValue;
        punto = origen;
        foreach (var e in EnemyBehaviour.All)
        {
            if (e == null || e.IsDead) continue;
            var cuerpo = e.GetComponent<CharacterController>();
            float radio = Radio(e), medio = cuerpo != null ? Mathf.Max(0f, cuerpo.height * 0.5f - radio) : 0.5f;
            Vector3 centro = cuerpo != null ? e.transform.TransformPoint(cuerpo.center) : e.transform.position;
            if ((centro - origen).sqrMagnitude > 36f) continue;

            float menor = float.MaxValue;
            Vector3 toque = centro;
            for (int i = 0; i <= 10; i++)
            {
                Vector3 p = origen + hacia * (meleeRange * i / 10f);
                Vector3 eje = centro + Vector3.up * Mathf.Clamp(p.y - centro.y, -medio, medio);
                float d = Vector3.Distance(p, eje) - radio;
                if (d >= menor) continue;
                menor = d;
                toque = eje + (origen - eje).normalized * radio;
            }

            bool delante;
            float separacion = Separacion(e, out delante);
            bool enLaVista = menor <= meleeRadius;
            if (!enLaVista && !(delante && separacion < distanciaEmpujon)) continue;

            // Primero los que se estan mirando
            float nota = separacion + (enLaVista ? 0f : 10f);
            if (nota >= notaMejor) continue;
            notaMejor = nota;
            mejor = e;
            punto = toque;
        }
        return mejor;
    }

    private void Cortar()
    {
        Vector3 origen = _cam.transform.position, hacia = _cam.transform.forward, punto;
        EnemyBehaviour objetivo = BuscarObjetivo(origen, hacia, out punto);
        SonarGolpe(objetivo != null, false);
        if (Vista != null) Vista.OnMelee(_tajo, 1f);
        if (objetivo == null) return;
        if (Vista != null) Vista.OnMeleeHit(_tajo);
        ManoMachete.Clavar(_cam, true);

        float dano = meleeDamage * (_conFuerza ? 1f : 0.5f);

        bool mata = objetivo.GetHealth() - dano <= 0f;
        FeedbackCombate.Impacto(punto, dano, mata);

        // El dano lo aplica el servidor (RequestDamage se encarga de pedirlo).
        // Se le pasa por donde entro el golpe y hacia donde iba: es lo que
        // usa el ragdoll para torcer el cuerpo por el sitio correcto.
        // Se mira que miembro se lleva el tajo: el servidor decide si se corta.
        Vector3 barrido = _cam.transform.TransformDirection(_tajo);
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
