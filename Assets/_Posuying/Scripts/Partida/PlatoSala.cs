using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Plato de la sala de espera: un estudio a oscuras, lejos del mapa, donde se ve a
// los jugadores antes de la partida. Suelo de hormigon que se pierde en la bruma,
// un foco calido de frente, dos contraluces frios y algo de atrezo en la penumbra.
//
// Es un prefab (Resources/Plato/PlatoSala) que crea Posuying > Sala > Generar plato
// y que se puede retocar a mano: mover luces, cambiar el atrezo, el perfil de
// postprocesado... SalaEspera lo pone en la escena la primera vez que hace falta.
//
// Por codigo se anade, bajo cada jugador, un anillo de luz (blanco; verde si esta
// listo; dorado el anfitrion) y una sombra de contacto que lo asienta en el suelo.
public class PlatoSala : MonoBehaviour
{
    public static PlatoSala Instancia { get; private set; }

    // Lejos del mapa y del bosque: ni se ve desde la partida ni la partida desde aqui
    public static readonly Vector3 Lugar = new Vector3(1500f, 0f, 160f);

    [Header("Fila")]
    [Tooltip("Centro de la fila de jugadores. Su flecha azul apunta hacia la camara.")]
    public Transform centroFila;
    [Tooltip("Separacion entre jugadores (metros)")]
    public float separacion = 1.3f;

    [Header("Camara de la fila")]
    public float distanciaCamara = 6.4f;
    public float alturaCamara = 1.3f;
    [Tooltip("A que altura mira. Mas bajo = los jugadores quedan mas arriba en pantalla")]
    public float alturaMirada = 1.05f;
    public float campoDeVision = 34f;
    [Tooltip("Vaiven lento de la camara, en metros (0 = quieta)")]
    public float vaiven = 0.12f;

    [Header("Camara de la taquilla (se acerca a tu personaje)")]
    public float distanciaTaquilla = 3.9f;
    public float alturaTaquilla = 1.12f;
    public float alturaMiradaTaquilla = 0.95f;
    [Tooltip("Cuanto queda tu personaje a la izquierda del centro, para dejar sitio al panel de la derecha")]
    public float desplazamientoTaquilla = 0.78f;
    public float campoDeVisionTaquilla = 32f;

    [Header("Bruma del plato")]
    public Color colorBruma = new Color(0.035f, 0.04f, 0.05f);
    [Tooltip("Metros a los que el suelo se pierde en la bruma")]
    public float visibilidad = 26f;

    [Header("Piezas")]
    public Light[] luces = new Light[0];
    public ParticleSystem polvo;
    [Tooltip("Postprocesado propio del plato (desenfoque de fondo, vineta, brillo)")]
    public Volume volumen;

    [Header("Bajo los jugadores")]
    public Material materialAnillo;
    public Material materialSombra;
    public float tamAnillo = 1.2f;
    public float tamSombra = 1f;

    private readonly List<Renderer> _anillos = new List<Renderer>();
    private readonly List<Renderer> _sombras = new List<Renderer>();
    private MaterialPropertyBlock _bloque;
    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    private DepthOfField _desenfoque;
    private bool _visible = true;

    public Vector3 Centro => centroFila != null ? centroFila.position : transform.position;

    public Vector3 Adelante
    {
        get
        {
            Vector3 f = centroFila != null ? centroFila.forward : transform.forward;
            f.y = 0f;
            return f.sqrMagnitude > 0.001f ? f.normalized : Vector3.forward;
        }
    }

    /// <summary>El plato de la escena; si no hay, lo crea desde Resources. Null si falta el prefab.</summary>
    public static PlatoSala Asegurar()
    {
        if (Instancia != null) return Instancia;
        var prefab = Resources.Load<PlatoSala>("Plato/PlatoSala");
        if (prefab == null) return null;
        var plato = Instantiate(prefab, Lugar, Quaternion.identity);   // va con la escena del mapa
        plato.name = "PlatoSala";
        return plato;
    }

    void Awake()
    {
        Instancia = this;
        // volumen.profile es una copia para esta partida: se puede tocar sin cambiar el asset
        if (volumen != null && volumen.sharedProfile != null && volumen.profile.TryGet(out _desenfoque))
        {
            // En movil el desenfoque cuesta demasiado para lo que aporta
            if (Plataforma.Tactil) _desenfoque.active = false;
        }
    }

    void OnDestroy()
    {
        if (Instancia == this) Instancia = null;
        if (volumen != null && volumen.HasInstantiatedProfile()) Destroy(volumen.profile);
    }

    /// <summary>Enciende o apaga el plato (luces, polvo, postprocesado). Apagado no cuesta nada.</summary>
    public void Mostrar(bool si)
    {
        if (_visible == si) return;
        _visible = si;
        foreach (var l in luces) if (l != null) l.enabled = si;
        if (polvo != null)
        {
            if (si) polvo.Play();
            else polvo.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
        if (volumen != null) volumen.enabled = si;
        if (!si) OcultarAnillosDesde(0);
    }

    /// <summary>Anillo y sombra del hueco 'i', a los pies de un jugador.</summary>
    public void Anillo(int i, Vector3 pies, Color color, float brillo)
    {
        while (_anillos.Count <= i)
        {
            _anillos.Add(CrearPlano("Anillo" + _anillos.Count, materialAnillo, tamAnillo, 0.012f));
            _sombras.Add(CrearPlano("Sombra" + _sombras.Count, materialSombra, tamSombra, 0.006f));
        }

        var anillo = _anillos[i];
        var sombra = _sombras[i];
        if (anillo == null || sombra == null) return;

        Vector3 suelo = new Vector3(pies.x, Centro.y, pies.z);
        anillo.transform.position = suelo + Vector3.up * 0.012f;
        sombra.transform.position = suelo + Vector3.up * 0.006f;
        if (!anillo.enabled) { anillo.enabled = true; sombra.enabled = true; }

        if (_bloque == null) _bloque = new MaterialPropertyBlock();
        anillo.GetPropertyBlock(_bloque);
        _bloque.SetColor(BaseColor, color * brillo);
        anillo.SetPropertyBlock(_bloque);
    }

    public void OcultarAnillosDesde(int n)
    {
        for (int i = n; i < _anillos.Count; i++)
        {
            if (_anillos[i] != null) _anillos[i].enabled = false;
            if (_sombras[i] != null) _sombras[i].enabled = false;
        }
    }

    /// <summary>Distancias de nitidez: lo que este mas alla de 'desde' empieza a desenfocarse.</summary>
    public void Enfocar(float desde, float hasta)
    {
        if (_desenfoque == null || !_desenfoque.active) return;
        _desenfoque.gaussianStart.value = desde;
        _desenfoque.gaussianEnd.value = Mathf.Max(desde + 0.5f, hasta);
    }

    private Renderer CrearPlano(string nombre, Material material, float tam, float altura)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        go.name = nombre;
        Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(transform, false);
        go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        go.transform.localScale = Vector3.one * tam;
        go.transform.position = Centro + Vector3.up * altura;
        var r = go.GetComponent<MeshRenderer>();
        r.sharedMaterial = material;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.enabled = false;
        return r;
    }
}
