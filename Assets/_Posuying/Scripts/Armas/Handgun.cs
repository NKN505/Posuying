using UnityEngine;

// La pistola. Lo que comparte con las demas armas de fuego (botones, fogonazo,
// sonidos) esta en ArmaDeFuego.
public class Handgun : ArmaDeFuego
{
    // ---------------------------------------------------------------
    // EFECTOS DEL ARMA
    //
    // El pack de Nokobot trae el fogonazo, el casquillo y la animacion
    // de corredera ya hechos. Aqui se enganchan todos desde Fire(), en
    // vez de usar los eventos de animacion que trae su demo: esos solo
    // llegan a componentes que esten en el MISMO GameObject que el
    // Animator, y este script vive en el arma, no en el modelo.
    // ---------------------------------------------------------------

    [Header("Referencias del arma")]
    [Tooltip("Animator del M1911 (el del prefab, con el parametro Fire).")]
    [SerializeField] private Animator gunAnimator;

    [Tooltip("CasingExit del prefab: por aqui sale el casquillo.")]
    [SerializeField] private Transform casingExitLocation;

    [Header("Prefabs de efectos")]
    [Tooltip("_Prefabs/45ACP Bullet_Casing.prefab del pack de Nokobot.")]
    [SerializeField] private GameObject casingPrefab;

    [Header("Ajustes de efectos")]
    [SerializeField] private float ejectPower = 150.0f;

    [Header("Sonido (Wwise)")]
    [Tooltip("Play_Last_Bullet_01: sustituye al disparo normal en la PENULTIMA bala")]
    [SerializeField] private AK.Wwise.Event lastBullet01Event;
    [Tooltip("Play_Last_Bullet_02: sustituye al disparo normal en la ULTIMA bala")]
    [SerializeField] private AK.Wwise.Event lastBullet02Event;

    // StringToHash una vez en vez de buscar por cadena en cada disparo.
    private static readonly int HashFire = Animator.StringToHash("Fire");


    protected override void Awake()
    {
        // La clase base captura el desfase del holder y el FOV de reposo.
        base.Awake();

        // Municion
        SetCapacity(15.0f);
        SetCurrentAmmo(15.0f);
        SetReserveAmmo(45.0f);

        // Estadisticas
        SetDamage(100.0f);
        SetCadency(0.3f);

        // Alcance maximo del rayo. El alcance EFECTIVO (donde el dano deja
        // de ser integro) se ajusta en el inspector: Effective Range.
        SetScope(50.0f);

        // Estados iniciales
        SetIsEmpty(false);
        SetIsFull(true);
        SetIsShooting(false);
        SetIsReloading(false);
        SetIsSwitchingWeapon(false);
        SetNoAmmo(GetReserveAmmo() <= 0.0f);
    }

    public override void Fire()
    {
        if (GetIsShooting() ||
            GetIsReloading() ||
            GetIsSwitchingWeapon())
        {
            return;
        }

        // Atascada por el chat: suena el clic, pero no gasta bala
        if (ModoTwitch.Dura(EventoTwitch.Atasco))
        {
            PostWithEnvironment(dryFireEvent, gameObject, GetRoom(transform.position));
            return;
        }

        if (GetCurrentAmmo() <= 0.0f)
        {
            SetIsEmpty(true);
            SetIsFull(false);
            SetIsShooting(false);

            // Clic en seco: el arma no dispara pero SI suena y mueve el
            // martillo. Que el jugador oiga que esta vacio es informacion.
            if (gunAnimator != null)
            {
                gunAnimator.SetTrigger(HashFire);
            }

            PostWithEnvironment(dryFireEvent, gameObject, GetRoom(transform.position));

            Debug.Log("Cargador vacio");
            return;
        }

        SetIsShooting(true);

        // Se mira ANTES de restar la bala: las dos ultimas suenan distinto
        float ammoBeforeShot = GetCurrentAmmo();

        SetCurrentAmmo(GetCurrentAmmo() - 1.0f);

        SetIsEmpty(GetCurrentAmmo() <= 0.0f);
        SetIsFull(GetCurrentAmmo() >= GetCapacity());
        SetNoAmmo(GetReserveAmmo() <= 0.0f);

        // Los enemigos con oido tienen que enterarse del disparo (antes solo lo
        // hacia el disparo de PlayerCombat, que ahora no actua con arma en mano)
        MakeShotNoise();

        // ---- LOGICA: el rayo decide que pasa ----
        if (ShootRay(GetCurrentSpread(), out RaycastHit hit, out Vector3 direction))
        {
            // Se mira ANTES del dano: si este tiro lo mata, sigue contando
            // como acierto. Un cadaver (ragdoll) no da hitmarker.
            EnemyBehaviour enemy = hit.collider.GetComponentInParent<EnemyBehaviour>();
            bool enemyWasAlive = enemy != null && enemy.GetHealth() > 0.0f;

            float dano = ApplyDamage(hit, direction);

            if (dano > 0.0f)
            {
                PlayHitSounds(hit, enemy, enemyWasAlive);

                Debug.Log(
                    $"Impacto en {hit.collider.name} a {hit.distance:0.0} m " +
                    $"-> {dano:0} de dano en {LastHitZone} " +
                    $"(x{ZonasCuerpo.Multiplicador(LastHitZone):0.00} zona, " +
                    $"x{GetDamageMultiplier(hit.distance):0.00} distancia)"
                );
            }
        }

        // ---- PRESENTACION: lo que el jugador ve y oye ----
        PlayShotEffects();
        PlayShotSound(ammoBeforeShot);

        CancelInvoke(nameof(StopShooting));
        Invoke(nameof(StopShooting), GetCadency());
    }


    //----------------------------------------------
    // EFECTOS
    //----------------------------------------------

    private void PlayShotEffects()
    {
        // Brazos: Fp_Pistol_Shoot (trigger Shoot en el Animator de fpArms)
        PlayShootAnimation();

        // Arma: corredera, martillo y gatillo
        PlayGunAnimation();

        SpawnMuzzleFlash();
        SpawnCasing();
        FlashMuzzleLight();
    }

    // Mueve corredera, martillo y gatillo. El clip dura 0.23 s, asi que
    // encaja de sobra dentro de la cadencia de 0.3.
    private void PlayGunAnimation()
    {
        if (gunAnimator == null)
        {
            return;
        }

        gunAnimator.SetTrigger(HashFire);
    }

    /* El casquillo SI va suelto en el mundo: tiene que caer al suelo y
    quedarse ahi, no seguir al arma.

    La fuerza lleva algo de aleatoriedad para que dos disparos seguidos no
    expulsen el casquillo exactamente igual. */

    private void SpawnCasing()
    {
        if (casingPrefab == null || casingExitLocation == null)
        {
            return;
        }

        GameObject casing = Instantiate(
            casingPrefab,
            casingExitLocation.position,
            casingExitLocation.rotation
        );

        if (casing.TryGetComponent(out Rigidbody rb))
        {
            Vector3 pushOrigin = casingExitLocation.position
                                 - casingExitLocation.right * 0.3f
                                 - casingExitLocation.up * 0.6f;

            rb.AddExplosionForce(
                Random.Range(ejectPower * 0.7f, ejectPower),
                pushOrigin,
                1.0f
            );

            rb.AddTorque(
                new Vector3(0.0f,
                            Random.Range(100.0f, 500.0f),
                            Random.Range(100.0f, 1000.0f)),
                ForceMode.Impulse
            );
        }

        Destroy(casing, effectsLifetime);
    }

    //----------------------------------------------
    // SONIDO (WWISE)
    //
    // Aqui solo se lanzan Events: que suena y como lo decide Wwise. Casi
    // todos los sonidos del arma cambian segun se este dentro o fuera
    // (Switch SG_Environment), asi que se fija el Switch justo antes.
    //----------------------------------------------

    private void PlayShotSound(float ammoBeforeShot)
    {
        AK.Wwise.Event evt = shotEvent;

        // Penultima bala -> Last_Bullet_01, ultima -> Last_Bullet_02
        AK.Wwise.Event special = null;
        if (ammoBeforeShot <= 1.0f)
        {
            special = lastBullet02Event;
        }
        else if (ammoBeforeShot <= 2.0f)
        {
            special = lastBullet01Event;
        }

        if (IsAssigned(special))
        {
            evt = special;
        }

        PostWithEnvironment(evt, gameObject, GetRoom(transform.position));

        // Que lo oigan tambien los demas jugadores, desde donde estoy
        AvisarDisparo();
    }
}
