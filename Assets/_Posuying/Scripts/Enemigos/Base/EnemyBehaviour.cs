using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

public abstract class EnemyBehaviour : Character
{
    [Header("IA")]
    public float detectionRadius = 10f;
    public float patrolRadius = 20f;
    [Tooltip("Si esta activo, el enemigo va siempre a por el jugador (no patrulla). Lo usan los enemigos de horda.")]
    public bool alwaysAggro = false;

    [Header("Objetivo inalcanzable")]
    [Tooltip("Que hacer cuando el jugador se sube a un sitio al que no hay NavMesh " +
             "(una caja, una plataforma suelta). Sin esto el enemigo llega al borde " +
             "de lo que puede pisar y se queda petrificado, que parece un bug. " +
             "Con esto merodea por debajo esperando a que baje.")]
    public bool merodearSiNoLlega = true;
    [Tooltip("Radio del merodeo alrededor del punto mas cercano al jugador")]
    public float radioMerodeo = 3.5f;
    [Tooltip("Cada cuanto elige un punto nuevo al merodear")]
    public float cadenciaMerodeo = 1.6f;

    /// <summary>
    /// True cuando tiene al jugador fichado pero no existe camino hasta el.
    /// Lo puede leer el HUD, el audio o cualquier script que quiera reaccionar.
    /// </summary>
    public bool ObjetivoInalcanzable { get { return _tieneRecorte; } }

    /// <summary>
    /// Ya ha muerto. Con ragdoll el cadaver se queda un rato en la escena antes
    /// de destruirse: mientras tanto NO debe pensar, hacer dano, contar para la
    /// horda ni salir en el minimapa. La vida viaja por red, asi que vale en
    /// todas las maquinas.
    /// </summary>
    public bool IsDead { get { return IsSpawned && GetHealth() <= 0f; } }

    // De que prefab del HordeDirector salio. Lo necesita el guardado del mundo
    // para poder recrearlo igual si cambia el host.
    [System.NonSerialized] public int prefabIndex = -1;

    [Header("Daño")]
    public float damageAmount = 10f;
    public float damageCooldown = 1f;
    private float _damageTimer = 0f;

    [Tooltip("Estado del Animator que se reproduce al golpear cuerpo a cuerpo. " +
             "Vacio = sin animacion (los enemigos de horda no tienen clip para esto). " +
             "Se llama asi y no 'attackState' porque el Acechador ya usa ese nombre " +
             "para su placaje, y dos campos serializados iguales rompen la herencia.")]
    public string estadoGolpe = "attack";
    [Tooltip("Cuanto dura la animacion del golpe")]
    public float duracionGolpe = 0.9f;

    // Lo busca solo: los enemigos que no lo lleven simplemente no se animan
    private EnemyLocomotionAnimator _locomocion;

    [Header("Muerte")]
    [Tooltip("Segundos que el cadaver se queda en el suelo antes de desaparecer. " +
             "Solo aplica si el enemigo tiene el componente RagdollDeath.")]
    public float segundosDeCadaver = 150f;

    protected NavMeshAgent agent;
    protected Transform player;
    protected enum State { Patrolling, Chasing }
    protected State state = State.Patrolling;

    // Recorte del destino cuando el objetivo esta en un sitio sin NavMesh conectado
    private bool _tieneRecorte;
    private bool _autoRepathOriginal = true;
    private float _tiempoHastaRecalcular;
    private float _tiempoDesdeElUltimoPunto;
    private Vector3 _anclaMerodeo;
    private NavMeshPath _rutaDePrueba;

    // Ultimo destino pedido por PedirDestino. El recorte se calcula contra ESTE
    // punto y no contra el jugador mas cercano: los enemigos complejos piden
    // otros sitios (huir, su nido, su puesto) y antes se les cambiaba el destino
    // por un merodeo junto a un jugador al que no iban.
    private Vector3 _objetivoPedido;
    private bool _hayObjetivoPedido;

    protected override void Awake()
    {
        base.Awake();

        SetIsLiving(true);
        SetIsPlayer(false);
        SetIsAvailable(true);
        SetIsJumping(false);

        agent = GetComponent<NavMeshAgent>();
        _locomocion = GetComponent<EnemyLocomotionAnimator>();

        // El esqueleto se anima SIEMPRE, se vea o no. Los enemigos nacen fuera de
        // la vista, y con el modo por defecto (animar solo lo visible) los huesos
        // del ragdoll se quedaban clavados en el punto de aparicion mientras el
        // enemigo se iba andando: llegaba la barra de vida, pero no el modelo.
        foreach (var animator in GetComponentsInChildren<Animator>(true))
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
    }

    // Todos los enemigos vivos, en todas las maquinas. Lo usa el minimapa para
    // no tener que rastrear la escena cada frame (con hordas de 30 seria caro).
    public static readonly System.Collections.Generic.List<EnemyBehaviour> All =
        new System.Collections.Generic.List<EnemyBehaviour>();

    // ---------- Huesos pegados al cuerpo ----------
    // Los huesos del ragdoll llevan Rigidbody con interpolacion. En vida eso hace que
    // la fisica los vuelva a poner donde estaban, y el que la animacion no recoloca
    // (la raiz del Nemesis, las patas del Alertador) se quedaba atras mientras el
    // enemigo andaba: malla estirada, o un enemigo invisible que pegaba igual.
    // Vivo, sin interpolar; se vuelve a poner cuando el cadaver cae.
    private RagdollDeath _muerte;
    private Rigidbody[] _huesos;
    private bool _huesosSuaves;

    private void SuavizarHuesos(bool si)
    {
        if (_huesos == null)
        {
            _muerte = GetComponent<RagdollDeath>();
            _huesos = GetComponentsInChildren<Rigidbody>(true);
        }
        _huesosSuaves = si;
        foreach (var hueso in _huesos)
            if (hueso != null && hueso.transform != transform)
                hueso.interpolation = si ? RigidbodyInterpolation.Interpolate : RigidbodyInterpolation.None;
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (!All.Contains(this)) All.Add(this);
        SuavizarHuesos(false);

        if (IsServer)
        {
            // Solo el servidor mueve a los enemigos
            SetNewPatrolTarget();
        }
        else if (agent != null)
        {
            // En los clientes el enemigo se mueve por NetworkTransform.
            // Si dejaramos el NavMeshAgent activo, pelearia contra la posicion recibida.
            agent.enabled = false;
        }

        // Ha entrado con la partida empezada: que lo vea como esta
        if (!IsServer && _cortadas.Value != 0)
        {
            _cuerpo = Desmembrable.De(this);
            _cuerpo.AplicarMascara(_cortadas.Value, _desgarradas.Value);
        }
    }

    protected override void Update()
    {
        base.Update();

        // Ya manda la fisica: ahora si conviene suavizar los huesos
        if (!_huesosSuaves && _muerte != null && _muerte.EnRagdoll) SuavizarHuesos(true);

        // La IA es autoridad del servidor: los clientes solo ven el resultado
        if (!IsServer) return;

        // Un cadaver no piensa
        if (IsDead) return;

        if (_damageTimer > 0f) _damageTimer -= Time.deltaTime;

        if (SeguirAturdido()) return;

        UpdateNearestPlayer();
        if (player == null) return;

        float distanceToPlayer = Vector3.Distance(transform.position, player.position);
        state = (alwaysAggro || distanceToPlayer < detectionRadius) ? State.Chasing : State.Patrolling;

        // Con el objetivo inalcanzable el agente entra en un ciclo destructivo:
        // autoRepath reintenta la ruta completa cada pocas decimas, cada reintento
        // TIRA el camino actual, y sin camino desiredVelocity cae a 0 y frena en
        // seco. Luego vuelve el trozo parcial y acelera. Eso es el diente de sierra.
        //
        // Medido: 2 reinicios por segundo, con has=0 rest=0 deseada=0 en cada fondo.
        //
        // La cura es no darle nunca un destino que no pueda alcanzar: se recorta al
        // punto alcanzable mas cercano, la ruta pasa a ser completa y autoRepath ya
        // no tiene nada que reintentar.
        ActualizarRecorte();

        // El switch se ejecuta SIEMPRE, tambien con el destino recortado. Chase()
        // no solo pide ruta: el Acechador comprueba ahi si lo estan mirando, el
        // Tanque mira sus zonas prohibidas, el Cobarde decide si huir. Saltarselo
        // les quita su mecanica. El recorte se aplica donde toca, dentro de
        // PedirDestino, no secuestrando el metodo entero.
        switch (state)
        {
            case State.Patrolling: Patrol(); break;
            case State.Chasing:   Chase();   break;
        }
        MantenerDistancia();
    }

    // ---------- No meterse dentro del jugador ----------
    // El NavMeshAgent no sabe que el jugador ocupa sitio y se le metia dentro. Se para
    // al tocarlo, que sigue siendo distancia de golpe, y lo encara. Si ya esta dentro
    // sale despacio: andando no se puede apartar a la horda, para eso esta el empujon.
    private const float VelocidadDeSalida = 2f;

    protected virtual void MantenerDistancia()
    {
        if (agent == null || !agent.enabled || !agent.isOnNavMesh || controller == null) return;

        foreach (var jugador in NetworkPlayer.AllPlayers)
        {
            if (jugador == null) continue;
            Vector3 fuera = transform.position - jugador.transform.position;
            if (Mathf.Abs(fuera.y) > 2.2f) continue;
            fuera.y = 0f;
            float d = fuera.magnitude, minima = controller.radius + RadioJugador(jugador) + 0.05f;
            if (d > minima + 0.1f) continue;

            fuera = d > 0.01f ? fuera / d : -transform.forward;
            float haciaDentro = Vector3.Dot(agent.velocity, fuera);
            if (haciaDentro < 0f) agent.velocity -= fuera * haciaDentro;
            if (d < minima) agent.Move(fuera * Mathf.Min(minima - d, VelocidadDeSalida * Time.deltaTime));

            if (jugador.transform == player && state == State.Chasing)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(-fuera),
                                                              agent.angularSpeed * Time.deltaTime);
        }
    }

    private static float RadioJugador(PlayerController jugador)
    {
        var cuerpo = jugador.GetComponent<CharacterController>();
        return cuerpo != null ? cuerpo.radius : 0.25f;
    }

    // Con varios jugadores, el enemigo va a por el que tenga mas cerca
    protected void UpdateNearestPlayer()
    {
        Transform nearest = null;
        float nearestSqr = float.MaxValue;

        var players = NetworkPlayer.AllPlayers;
        for (int i = 0; i < players.Count; i++)
        {
            var p = players[i];
            if (p == null) continue;

            // A los abatidos se les deja en paz: ya no son una amenaza y ademas
            // asi el companero puede acercarse a levantarlos
            var downed = p.GetComponent<PlayerDownedState>();
            if (downed != null && !downed.CanAct) continue;

            float sqr = (p.transform.position - transform.position).sqrMagnitude;
            if (sqr < nearestSqr)
            {
                nearestSqr = sqr;
                nearest = p.transform;
            }
        }

        // Los supervivientes NPC tambien valen como presa: si no, los enemigos
        // los atravesarian sin inmutarse y no servirian para probar nada.
        var npcs = NpcSurvivor.All;
        for (int i = 0; i < npcs.Count; i++)
        {
            var npc = npcs[i];
            if (npc == null) continue;

            float sqr = (npc.transform.position - transform.position).sqrMagnitude;
            if (sqr < nearestSqr)
            {
                nearestSqr = sqr;
                nearest = npc.transform;
            }
        }

        player = nearest;
    }

    public override void OnNetworkDespawn()
    {
        All.Remove(this);
        base.OnNetworkDespawn();
    }

    // Red de seguridad: si un enemigo se destruye sin pasar por el despawn
    // (cambio de escena, reinicio de partida) no debe quedar en la lista.
    public override void OnDestroy()
    {
        All.Remove(this);
        base.OnDestroy();
    }

    // ---------------------------------------------------------------------
    // Recorte del destino cuando el objetivo es inalcanzable.
    //
    // El jugador puede acabar en sitios sin NavMesh conectado: encima de una caja,
    // en una plataforma suelta, o en otra de las islas en que esta partido el mapa.
    // Pedirle al agente que vaya ahi no solo no funciona, es que lo ROMPE (ver el
    // comentario de arriba sobre autoRepath).
    //
    // Aqui se calcula, como mucho dos veces por segundo, si hay camino de verdad.
    // Si no lo hay, el destino se recorta al ultimo punto alcanzable y el enemigo
    // merodea por ahi esperando. En cuanto vuelve a haber camino completo se suelta
    // el recorte y Chase() retoma el mando sin enterarse de nada.
    // ---------------------------------------------------------------------
    private void ActualizarRecorte()
    {
        if (!merodearSiNoLlega) { SoltarRecorte(); return; }
        if (!_hayObjetivoPedido || agent == null || !agent.enabled || !agent.isOnNavMesh) { SoltarRecorte(); return; }

        _tiempoHastaRecalcular -= Time.deltaTime;
        if (_tiempoHastaRecalcular > 0f) return;
        _tiempoHastaRecalcular = 0.5f;

        if (_rutaDePrueba == null) _rutaDePrueba = new NavMeshPath();

        bool hayCamino =
            NavMesh.CalculatePath(transform.position, _objetivoPedido, agent.areaMask, _rutaDePrueba) &&
            _rutaDePrueba.status == NavMeshPathStatus.PathComplete;

        if (hayCamino) { SoltarRecorte(); return; }

        int esquinas = _rutaDePrueba.corners.Length;
        if (esquinas == 0) { SoltarRecorte(); return; }

        // Ultimo punto al que si se puede llegar acercandose al objetivo
        _anclaMerodeo = _rutaDePrueba.corners[esquinas - 1];

        if (!_tieneRecorte)
        {
            _tieneRecorte = true;
            _tiempoDesdeElUltimoPunto = cadenciaMerodeo;   // elige punto ya

            // Mientras nosotros llevamos el destino, autoRepath solo estorba: es
            // justo quien provoca el frenazo periodico.
            _autoRepathOriginal = agent.autoRepath;
            agent.autoRepath = false;
        }
    }

    private void SoltarRecorte()
    {
        if (!_tieneRecorte) return;
        _tieneRecorte = false;
        if (agent != null && agent.enabled) agent.autoRepath = _autoRepathOriginal;
    }

    /// <summary>
    /// Unico sitio por el que se pide ruta. Las subclases deben usar esto en vez
    /// de agent.SetDestination: si el objetivo esta recortado por inalcanzable,
    /// aqui se sustituye por el punto alcanzable mas cercano. Llamando al agente
    /// directamente se saltarian el recorte y volveria el diente de sierra.
    /// </summary>
    protected void PedirDestino(Vector3 objetivo)
    {
        if (agent == null || !agent.enabled || !agent.isOnNavMesh) return;

        // Si el destino cambia de sitio de verdad (no un jugador que se mueve un
        // poco), el recorte calculado para el anterior ya no vale. La siguiente
        // comprobacion (como mucho medio segundo) decide si hace falta otro.
        if (_tieneRecorte && _hayObjetivoPedido && (objetivo - _objetivoPedido).sqrMagnitude > 25f)
            SoltarRecorte();

        _objetivoPedido = objetivo;
        _hayObjetivoPedido = true;

        if (_tieneRecorte) { IrAlPuntoRecortado(); return; }

        agent.SetDestination(objetivo);
    }

    private void IrAlPuntoRecortado()
    {
        if (agent == null || !agent.enabled || !agent.isOnNavMesh) return;

        _tiempoDesdeElUltimoPunto += Time.deltaTime;
        if (_tiempoDesdeElUltimoPunto < cadenciaMerodeo && agent.hasPath) return;
        _tiempoDesdeElUltimoPunto = 0f;

        Vector2 c = Random.insideUnitCircle * radioMerodeo;
        Vector3 candidato = _anclaMerodeo + new Vector3(c.x, 0f, c.y);

        NavMeshHit hit;
        Vector3 destino = NavMesh.SamplePosition(candidato, out hit, radioMerodeo, agent.areaMask)
            ? hit.position : _anclaMerodeo;

        agent.SetDestination(destino);
    }

    protected virtual void Patrol()
    {
        if (agent == null || !agent.enabled || !agent.isOnNavMesh) return;

        if (!agent.hasPath || agent.remainingDistance < 1f)
            SetNewPatrolTarget();
    }

    protected abstract void Chase();

    // Los enemigos se destruyen al morir. Al hacerlo en el servidor sobre un objeto
    // de red, Netcode se encarga de eliminarlo tambien en todos los clientes.
    //
    // Si el enemigo tiene ragdoll montado, primero cae y el cuerpo se queda un
    // rato en el suelo. Destruirlo en el mismo frame haria que el ragdoll no
    // llegase a verse nunca.
    protected override void Die()
    {
        if (!IsServer) return;

        EstadisticasPartida.SumarBaja(UltimoAtacante);   // para la pantalla de resultados

        if (MorirConRagdoll())
        {
            Destroy(gameObject, segundosDeCadaver);
            return;
        }

        Destroy(gameObject);
    }

    protected void SetNewPatrolTarget()
    {
        Vector3 randomDirection = Random.insideUnitSphere * patrolRadius + transform.position;
        NavMeshHit hit;
        // La misma mascara de areas que usa el agente (antes "1", solo Walkable,
        // mientras el resto del codigo usaba todas las areas)
        int areas = agent != null ? agent.areaMask : NavMesh.AllAreas;
        if (NavMesh.SamplePosition(randomDirection, out hit, patrolRadius, areas))
            PedirDestino(hit.position);
    }

    void OnTriggerStay(Collider other)
    {
        // El dano a los jugadores solo lo aplica el servidor (y no mientras se apaga la red)
        if (!IsServer || !NetworkManager.IsListening) return;

        // Un cadaver no hace dano, y quien no hace dano (el Alertador) tampoco
        // debe lanzar la animacion de golpe
        if (IsDead || damageAmount <= 0f || Aturdido) return;

        // Tampoco se remata a quien ya esta en el suelo
        var downedTarget = other.GetComponent<PlayerDownedState>();
        if (downedTarget != null && !downedTarget.CanAct) return;

        if (other.CompareTag("Player") && _damageTimer <= 0f)
        {
            Character playerChar = other.GetComponent<Character>();
            if (playerChar != null)
            {
                // El zarpazo entra por donde esta el enemigo y empuja hacia
                // donde esta la victima: asi el ragdoll cae en la direccion
                // del golpe en vez de desplomarse recto.
                Vector3 punto = other.ClosestPoint(transform.position + Vector3.up);
                Vector3 direccion = other.transform.position - transform.position;
                direccion.y = 0f;

                playerChar.TakeDamage(damageAmount * FactorDano, punto, direccion);
                if (downedTarget != null && downedTarget.IsDowned) ModoTwitch.HaTumbado(Nombre, downedTarget);
                _damageTimer = damageCooldown;

                // La animacion tiene que verse en todas las maquinas, no solo en
                // la del anfitrion: el dano es del servidor, el espectaculo no.
                AnimarAtaqueRpc();
            }
        }
    }

    /// <summary>
    /// Reproduce el zarpazo en todas las maquinas. Es un solo sitio para los trece
    /// enemigos: todos hacen dano por el mismo trigger, asi que todos se animan
    /// aqui. Si un enemigo no tiene EnemyLocomotionAnimator o su controlador no
    /// tiene el estado, no pasa nada: se queda como estaba.
    /// </summary>
    [Rpc(SendTo.Everyone)]
    private void AnimarAtaqueRpc()
    {
        if (_locomocion == null || string.IsNullOrEmpty(estadoGolpe)) return;
        _locomocion.PlayOneShot(estadoGolpe, duracionGolpe);
    }

    // ---------- Empujon ----------
    // El jugador aparta de un empujon a los que tiene encima: salen hacia atras y se
    // quedan un momento aturdidos, sin andar ni pegar. Lo mueve el servidor; el
    // tambaleo lo pone cada maquina.

    /// <summary>Los grandes no se mueven de un empujon: a esos se les corta siempre.</summary>
    public virtual bool SePuedeEmpujar { get { return true; } }
    /// <summary>Vale en todas las maquinas.</summary>
    public bool Aturdido { get { return Time.time < _aturdidoHasta; } }

    private float _aturdidoHasta;
    private Vector3 _empuje;                 // velocidad que le queda del empujon (servidor)
    private bool _parado, _estabaParado;
    private const float FrenoEmpuje = 7f;

    /// <summary>'distancia' en metros, lo que sale hacia atras; 'segundos', lo que tarda en volver a la carga.</summary>
    public void RequestEmpujon(Vector3 direccion, float distancia, float segundos)
    {
        if (IsServer) Empujar(direccion, distancia, segundos);
        else EmpujonRpc(direccion, distancia, segundos);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void EmpujonRpc(Vector3 direccion, float distancia, float segundos) { Empujar(direccion, distancia, segundos); }

    private void Empujar(Vector3 direccion, float distancia, float segundos)
    {
        if (IsDead || !SePuedeEmpujar) return;
        direccion.y = 0f;
        direccion = direccion.normalized;
        distancia = Mathf.Clamp(distancia, 0f, 3f);
        segundos = Mathf.Clamp(segundos, 0f, 2f);
        _empuje = direccion * distancia * FrenoEmpuje;
        AturdirRpc(direccion, segundos);
    }

    [Rpc(SendTo.Everyone)]
    private void AturdirRpc(Vector3 direccion, float segundos)
    {
        _aturdidoHasta = Time.time + segundos;
        if (_locomocion != null) _locomocion.PlayOneShot(_locomocion.idleState, segundos);
        Tambaleo.Dar(this, direccion, segundos);
    }

    // Solo servidor. True mientras no deba pensar.
    private bool SeguirAturdido()
    {
        bool enMalla = agent != null && agent.enabled && agent.isOnNavMesh;
        if (!Aturdido)
        {
            if (_parado && enMalla) agent.isStopped = _estabaParado;
            _parado = false;
            return false;
        }
        if (!_parado)
        {
            _parado = true;
            _estabaParado = enMalla && agent.isStopped;
            var arma = GetComponent<EnemyRangedAttack>();
            if (arma != null) arma.Cancelar();
        }
        if (enMalla)
        {
            agent.isStopped = true;
            agent.velocity = Vector3.zero;
        }
        MoverEmpujado(_empuje * Time.deltaTime);
        _empuje *= Mathf.Exp(-FrenoEmpuje * Time.deltaTime);
        return true;
    }

    // Move respeta el NavMesh: no atraviesa paredes ni se cae del mapa
    protected virtual void MoverEmpujado(Vector3 paso)
    {
        if (agent != null && agent.enabled && agent.isOnNavMesh) agent.Move(paso);
    }

    // ---------- Nombre ----------

    // El de alguien del chat de Twitch, encima de la barra de vida (ver ModoTwitch)
    private readonly NetworkVariable<Unity.Collections.FixedString32Bytes> _nombre =
        new NetworkVariable<Unity.Collections.FixedString32Bytes>();
    private string _nombreLeido = "";
    private Unity.Collections.FixedString32Bytes _nombreDe;

    /// <summary>Vacio en casi todos. Vale en todas las maquinas.</summary>
    public string Nombre
    {
        get
        {
            if (!_nombre.Value.Equals(_nombreDe)) { _nombreDe = _nombre.Value; _nombreLeido = _nombreDe.ToString(); }
            return _nombreLeido;
        }
    }

    /// <summary>Hasta 25 letras. Solo servidor, y con el enemigo ya creado en la red.</summary>
    public void PonerNombre(string nombre)
    {
        if (!IsServer || !IsSpawned) return;
        nombre = nombre ?? "";
        _nombre.Value = nombre.Length > 25 ? nombre.Substring(0, 25) : nombre;
    }

    // ---------- Desmembramiento ----------
    // El que golpea elige el miembro que ve bajo la hoja (Desmembrable.ElegirPieza)
    // y lo manda con el dano. El servidor lleva la vida de cada miembro: se corta
    // al agotarse, o si el golpe mata. Entonces avisa a todos y cada maquina hace
    // el corte. Sin cabeza muere; sin piernas se arrastra; sin brazos pega menos.

    private Desmembrable _cuerpo;                    // null hasta el primer corte
    private readonly System.Collections.Generic.Dictionary<int, float> _vidaMiembro =
        new System.Collections.Generic.Dictionary<int, float>();
    // Que piezas le faltan (un bit cada una), para quien entre mas tarde
    private readonly NetworkVariable<int> _cortadas = new NetworkVariable<int>(
        0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    // De esas, cuales arranco la escopeta (el munon es otro)
    private readonly NetworkVariable<int> _desgarradas = new NetworkVariable<int>(
        0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    /// <summary>Velocidad que le queda (1 entero). Multiplicar por esto al poner agent.speed.</summary>
    public float FactorVelocidad { get { return (_cuerpo != null ? _cuerpo.FactorVelocidad : 1f) * ModoTwitch.FactorVelocidad; } }
    /// <summary>Dano que le queda a sus golpes (1 entero).</summary>
    public float FactorDano { get { return _cuerpo != null ? _cuerpo.FactorDano : 1f; } }
    public bool SinBrazos { get { return _cuerpo != null && _cuerpo.SinBrazos; } }
    public bool Arrastra { get { return _cuerpo != null && _cuerpo.Arrastra; } }

    /// <summary>
    /// Dano con posible corte. 'pieza' = -1 si no hay miembro bajo la hoja;
    /// 'calidad' (0 a 1), lo limpio que entra el tajo en ese miembro.
    /// </summary>
    public void RequestDamageConCorte(float amount, Vector3 punto, Vector3 direccion, int pieza, float calidad = 1f)
    {
        if (IsServer)
        {
            UltimoAtacante = NetworkManager.LocalClientId;
            AplicarDanoConCorte(amount, punto, direccion, pieza, calidad);
        }
        else DanoConCorteRpc(amount, punto, direccion, pieza, calidad);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void DanoConCorteRpc(float amount, Vector3 punto, Vector3 direccion, int pieza, float calidad, RpcParams rpcParams = default)
    {
        UltimoAtacante = rpcParams.Receive.SenderClientId;
        AplicarDanoConCorte(amount, punto, direccion, pieza, calidad);
    }

    private void AplicarDanoConCorte(float amount, Vector3 punto, Vector3 direccion, int pieza, float calidad)
    {
        bool estabaVivo = GetHealth() > 0f;
        TakeDamage(amount, punto, direccion);
        if (!estabaVivo) return;

        var cuerpo = Desmembrable.De(this);
        if (!cuerpo.SePuedeCortar(pieza)) return;

        if (GetHealth() > 0f)
        {
            float queda;
            if (!_vidaMiembro.TryGetValue(pieza, out queda)) queda = VidaDeMiembro(cuerpo.Tipo(pieza));
            queda -= amount * Mathf.Clamp01(calidad);
            _vidaMiembro[pieza] = queda;
            if (queda > 0f) return;

            // Sin cabeza no hay enemigo
            if (cuerpo.Tipo(pieza) == TipoMiembro.Cabeza) TakeDamage(GetHealth(), punto, direccion);
        }
        Perder(pieza, direccion, false);
    }

    private void Perder(int pieza, Vector3 direccion, bool desgarrado)
    {
        // Despues del dano: el ClientRpc del ragdoll sale antes que el del corte
        float antes = FactorVelocidad;
        _cortadas.Value |= 1 << pieza;
        if (desgarrado) _desgarradas.Value |= 1 << pieza;
        CortarRpc(pieza, direccion, desgarrado);

        // Los que ponen la velocidad una sola vez (los de horda) se frenan aqui
        if (agent != null) agent.speed *= FactorVelocidad / Mathf.Max(0.01f, antes);
    }

    // ---------- Escopeta ----------
    // Un solo aviso por disparo: el dano total y cuanto se ha llevado cada miembro
    // (0 si estaba lejos: entonces solo hiere).

    public void RequestDamagePerdigones(float total, Vector3 punto, Vector3 direccion, byte[] piezas, float[] danos)
    {
        if (IsServer)
        {
            UltimoAtacante = NetworkManager.LocalClientId;
            AplicarPerdigones(total, punto, direccion, piezas, danos);
        }
        else PerdigonesRpc(total, punto, direccion, piezas, danos);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void PerdigonesRpc(float total, Vector3 punto, Vector3 direccion, byte[] piezas, float[] danos, RpcParams rpcParams = default)
    {
        UltimoAtacante = rpcParams.Receive.SenderClientId;
        AplicarPerdigones(total, punto, direccion, piezas, danos);
    }

    private void AplicarPerdigones(float total, Vector3 punto, Vector3 direccion, byte[] piezas, float[] danos)
    {
        bool estabaVivo = GetHealth() > 0f;
        TakeDamage(total, punto, direccion);
        if (!estabaVivo || piezas == null || danos == null) return;

        var cuerpo = Desmembrable.De(this);
        for (int i = 0; i < piezas.Length && i < danos.Length; i++)
        {
            int pieza = piezas[i];
            if (!cuerpo.SePuedeCortar(pieza)) continue;
            float vida = VidaDeMiembro(cuerpo.Tipo(pieza)), queda;
            if (!_vidaMiembro.TryGetValue(pieza, out queda)) queda = vida;
            queda -= danos[i];
            _vidaMiembro[pieza] = queda;

            // Si el tiro lo mata, basta con haberle destrozado medio miembro
            if (queda > (GetHealth() > 0f ? 0f : vida * 0.5f)) continue;

            if (GetHealth() > 0f && cuerpo.Tipo(pieza) == TipoMiembro.Cabeza) TakeDamage(GetHealth(), punto, direccion);
            Perder(pieza, direccion, true);
        }
    }

    // ---------- Heridas ----------

    /// <summary>
    /// Marca en la piel los balazos, en todas las maquinas. Se llama donde se dispara
    /// y devuelve donde ha dado cada bala en la malla (las que la tocan).
    /// </summary>
    public System.Collections.Generic.List<Desmembrable.Toque> MarcarHeridas(Vector3 origen, Vector3[] direcciones, float distancia)
    {
        // La distancia es hasta la capsula: el cuerpo puede estar algo mas adentro
        var toques = Desmembrable.De(this).Tocar(origen, direcciones, distancia + 1.5f);
        if (toques.Count > 0 && IsSpawned)
        {
            var heridas = new Desmembrable.HeridaRed[toques.Count];
            for (int i = 0; i < heridas.Length; i++) heridas[i] = toques[i].herida;
            HeridasRpc(heridas);
        }
        return toques;
    }

    [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Everyone)]
    private void HeridasRpc(Desmembrable.HeridaRed[] heridas)
    {
        Desmembrable.De(this).Marcar(heridas);
    }

    private float VidaDeMiembro(TipoMiembro tipo)
    {
        var ajustes = AjustesGore.Cargar();
        float parte = tipo == TipoMiembro.Cabeza ? ajustes.vidaCabeza
                    : tipo == TipoMiembro.Pierna ? ajustes.vidaPierna : ajustes.vidaBrazo;
        return GetMaxHealth() * parte;
    }

    [Rpc(SendTo.Everyone)]
    private void CortarRpc(int pieza, Vector3 direccion, bool desgarrado)
    {
        _cuerpo = Desmembrable.De(this);
        _cuerpo.Cortar(pieza, direccion, true, desgarrado);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, detectionRadius);
        Gizmos.color = Color.blue;
        Gizmos.DrawWireSphere(transform.position, patrolRadius);
    }
}
