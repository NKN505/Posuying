using UnityEngine;

// Lo comun a las armas de fuego (pistola, escopeta...): leer los botones de
// disparar y recargar, el fogonazo, la luz y los sonidos con sala.
// Cada arma pone sus numeros y su Fire().
public abstract class ArmaDeFuego : Weapon
{
    [Header("Fogonazo")]
    [Tooltip("Barrel_Location del prefab: de aqui sale el fogonazo.")]
    [SerializeField] protected Transform barrelLocation;

    [Tooltip("Effects/MuzzleFlash.prefab del pack de Nokobot.")]
    [SerializeField] protected GameObject muzzleFlashPrefab;

    [Tooltip("Point Light hija de Barrel_Location, APAGADA por defecto. " +
             "En un juego de terror esto vale mas que el propio fogonazo: " +
             "es lo que ilumina el pasillo durante dos fotogramas.")]
    [SerializeField] protected Light muzzleLight;

    [SerializeField] protected float effectsLifetime = 2.0f;
    [SerializeField] protected float muzzleLightIntensity = 8.0f;
    [SerializeField] protected float muzzleLightTime = 0.05f;

    [Header("Sonido comun (Wwise)")]
    [Tooltip("Disparo")]
    [SerializeField] protected AK.Wwise.Event shotEvent;
    [Tooltip("Play_Pistol_Dryfire: clic con el cargador vacio")]
    [SerializeField] protected AK.Wwise.Event dryFireEvent;
    [Tooltip("Play_Pistol_Reload_Animation")]
    [SerializeField] protected AK.Wwise.Event reloadEvent;
    [Tooltip("Play_Pistol_HitMarker: confirma al jugador que ha acertado")]
    [SerializeField] protected AK.Wwise.Event hitMarkerEvent;
    [Tooltip("Play_Body_Impact: suena en el enemigo alcanzado")]
    [SerializeField] protected AK.Wwise.Event bodyImpactEvent;

    [Header("Interior / exterior (Switch de Wwise)")]
    [Tooltip("Nombre del Switch Group en Wwise")]
    [SerializeField] protected string environmentSwitchGroup = "SG_Environment";
    [SerializeField] protected string insideSwitch = "Inside";
    [SerializeField] protected string outsideSwitch = "Outside";
    [Tooltip("Si hay techo a menos de estos metros por encima, se considera interior")]
    [SerializeField] protected float roofCheckDistance = 12.0f;

    [Tooltip("Segundos que vive el emisor temporal del impacto en el cuerpo")]
    [SerializeField] protected float bodyImpactEmitterLife = 3.0f;

    protected override void Awake()
    {
        // La clase base captura el desfase del holder y el FOV de reposo.
        base.Awake();

        // El "muzzle" del prefab apuntaba a un asset (el prefab de la estela) y
        // no al canon de ESTA pistola, asi que la estela salia de un punto fijo
        // del mundo. Si no es un objeto de la escena, se usa Barrel_Location.
        Transform muzzle = GetMuzzle();
        if (barrelLocation != null && (muzzle == null || !muzzle.gameObject.scene.IsValid()))
        {
            SetMuzzle(barrelLocation);
        }

        // La luz del fogonazo empieza siempre apagada.
        if (muzzleLight != null)
        {
            muzzleLight.enabled = false;
        }

        // Wwise solo reproduce sobre objetos registrados: el arma es el
        // emisor de sus propios sonidos (disparo, recarga, clic en seco).
        if (GetComponent<AkGameObj>() == null)
        {
            gameObject.AddComponent<AkGameObj>();
        }
    }

    protected override void Update()
    {
        // La clase base lee el boton de apuntar y aplica el zoom.
        base.Update();

        // Con una ventana de interfaz abierta, los clics son para la UI.
        // Abatido no se dispara ni se recarga.
        if (UIState.BlocksGameplay || !OwnerCanAct)
        {
            return;
        }

        if (Controles.Pulsado(Accion.Disparar))
        {
            Fire();
        }

        if (Controles.Pulsado(Accion.Recargar))
        {
            if (GetReserveAmmo() <= 0.0f)
            {
                Debug.Log("Sin municion de reserva");
            }
            else if (GetIsFull())
            {
                Debug.Log("El cargador ya esta lleno");
            }
            else
            {
                bool wasReloading = GetIsReloading();
                Reload();

                // Reload() puede negarse (abatido, cambiando de arma...):
                // solo suena si la recarga ha empezado de verdad.
                if (!wasReloading && GetIsReloading())
                {
                    PostWithEnvironment(reloadEvent, gameObject, GetRoom(transform.position));
                }

                Debug.Log("RELOADING");
            }
        }
    }

    /* El fogonazo se instancia COMO HIJO del canon.

    Nokobot lo suelta en el mundo, que vale para un arma de tercera
    persona. En primera persona el arma se mueve mucho (sway, retroceso,
    apuntado) y un fogonazo suelto se quedaria flotando detras. */

    protected void SpawnMuzzleFlash()
    {
        if (muzzleFlashPrefab == null || barrelLocation == null)
        {
            return;
        }

        GameObject flash = Instantiate(
            muzzleFlashPrefab,
            barrelLocation.position,
            barrelLocation.rotation,
            barrelLocation
        );

        Destroy(flash, effectsLifetime);
    }

    // Destello corto. Se apaga con Invoke en vez de con una corrutina
    // para poder cancelarlo limpiamente si se dispara en rafaga.
    protected void FlashMuzzleLight()
    {
        if (muzzleLight == null)
        {
            return;
        }

        muzzleLight.intensity = muzzleLightIntensity;
        muzzleLight.enabled = true;

        CancelInvoke(nameof(TurnOffMuzzleLight));
        Invoke(nameof(TurnOffMuzzleLight), muzzleLightTime);
    }

    protected void TurnOffMuzzleLight()
    {
        if (muzzleLight != null)
        {
            muzzleLight.enabled = false;
        }
    }

    //----------------------------------------------
    // SONIDO (WWISE)
    //----------------------------------------------

    protected void AvisarDisparo()
    {
        var red = GetComponentInParent<NetworkPlayer>();
        if (red != null) red.AvisarDisparo(this);
    }

    /// <summary>
    /// El disparo de OTRO jugador, tal como se oye en esta maquina. En las copias
    /// remotas esta arma esta apagada (va con las manos de primera persona), asi
    /// que suena sobre el cuerpo del jugador, que es lo que si existe aqui.
    /// </summary>
    public void PlayRemoteShot(GameObject emitter)
    {
        if (emitter == null || !IsAssigned(shotEvent)) return;
        PostWithEnvironment(shotEvent, emitter, GetRoom(emitter.transform.position));
    }

    protected void PlayHitSounds(RaycastHit hit, EnemyBehaviour enemy, bool enemyWasAlive)
    {
        if (enemy == null)
        {
            return;
        }

        // Hitmarker: es informacion para quien dispara, suena en el arma.
        // Solo al acertar a un enemigo VIVO.
        if (enemyWasAlive && IsAssigned(hitMarkerEvent))
        {
            hitMarkerEvent.Post(gameObject);
        }

        // Impacto: NO se lanza sobre el enemigo. Si el tiro lo mata, el
        // enemigo se destruye en ese mismo frame y Wwise corta todo lo que
        // sonaba en el. Se usa un emisor temporal en el punto del impacto.
        if (IsAssigned(bodyImpactEvent))
        {
            GameObject emitter = new GameObject("BodyImpact (Wwise)");
            emitter.transform.position = hit.point;
            emitter.AddComponent<AkGameObj>();

            PostWithEnvironment(bodyImpactEvent, emitter, GetRoom(hit.point, enemy.transform));

            Destroy(emitter, bodyImpactEmitterLife);
        }
    }

    protected void PostWithEnvironment(AK.Wwise.Event evt, GameObject emitter, WwiseRoomSize room)
    {
        if (!IsAssigned(evt) || emitter == null)
        {
            return;
        }

        // Switch: elige la version seca (Inside) o la de calle (Outside)
        if (!string.IsNullOrEmpty(environmentSwitchGroup))
        {
            AkUnitySoundEngine.SetSwitch(
                environmentSwitchGroup,
                room == WwiseRoomSize.Outside ? outsideSwitch : insideSwitch,
                emitter);
        }

        // Aux Send: la reverb de la sala (fuera, ninguna)
        WwiseRoomAcoustics.ApplyReverb(emitter, room);

        evt.Post(emitter);
    }

    protected static bool IsAssigned(AK.Wwise.Event evt)
    {
        return evt != null && evt.IsValid();
    }

    /* Dentro (y que sala) o fuera. Lo mide WwiseRoomAcoustics: techo
    encima = dentro, y el ancho de la sala elige el Aux Bus. Se ignoran los
    colliders del propio jugador y los del enemigo alcanzado. */

    protected WwiseRoomSize GetRoom(Vector3 position, Transform alsoIgnore = null)
    {
        return WwiseRoomAcoustics.GetRoom(position, transform, alsoIgnore, roofCheckDistance);
    }

    // Si el arma se guarda a mitad de disparo, que no se quede la luz
    // encendida ni el flag de disparo colgado.
    protected override void OnDisable()
    {
        base.OnDisable();

        CancelInvoke(nameof(TurnOffMuzzleLight));
        TurnOffMuzzleLight();
    }
}
