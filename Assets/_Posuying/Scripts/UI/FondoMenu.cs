using UnityEngine;

// Fondo vivo del menu de inicio: la camara del menu recorre despacio unas calles del
// mapa metidas en la bruma, plano a plano, con un fundido a negro entre planos.
// Sustituye a la imagen fija de antes.
//
// La pone MenuCamera en su mismo objeto. Solo se mueve mientras esa camara esta
// encendida (fuera de partida). El fundido entre planos lo pinta MainMenuUI por
// debajo de la interfaz, leyendo Oscuridad.
public class FondoMenu : MonoBehaviour
{
    /// <summary>Lo oscuro que debe verse el fondo ahora (0..1), para el fundido entre planos.</summary>
    public static float Oscuridad { get; private set; } = 1f;

    private struct Plano
    {
        public Vector3 desde, hasta;
        public Vector2 giroDesde, giroHasta;   // (inclinacion, rumbo) en grados
        public float segundos;
        public Vector3 farola;                 // donde va la luz de ese plano
    }

    // Planos elegidos recorriendo el mapa (calles de la salida y el cementerio).
    // La camara avanza despacio unos metros mientras gira un poco.
    private static readonly Plano[] Planos =
    {
        // Calle entre bloques que se pierde en la bruma
        new Plano { desde = new Vector3(-25.5f, 1.55f, 34.5f), hasta = new Vector3(-25.3f, 1.62f, 29f),
                    giroDesde = new Vector2(2f, 180f), giroHasta = new Vector2(0.5f, 184f), segundos = 15f,
                    farola = new Vector3(-27.2f, 6.2f, 21f) },
        // Verja del cementerio
        new Plano { desde = new Vector3(-112f, 1.3f, -46.6f), hasta = new Vector3(-108.9f, 1.36f, -43.5f),
                    giroDesde = new Vector2(1.5f, 41f), giroHasta = new Vector2(0f, 48f), segundos = 15f,
                    farola = new Vector3(-100.5f, 5.5f, -36.5f) },
        // Callejon hacia el bloque de viviendas
        new Plano { desde = new Vector3(-11.5f, 1.5f, 57f), hasta = new Vector3(-11.9f, 1.58f, 52f),
                    giroDesde = new Vector2(1f, 183f), giroHasta = new Vector2(-1f, 176f), segundos = 15f,
                    farola = new Vector3(-13.5f, 6f, 44f) },
        // Barricada de tablones
        new Plano { desde = new Vector3(-111.9f, 1.9f, 94.4f), hasta = new Vector3(-110.1f, 1.93f, 92.6f),
                    giroDesde = new Vector2(3f, 131f), giroHasta = new Vector2(1.5f, 139f), segundos = 15f,
                    farola = new Vector3(-100f, 5.5f, 84f) },
        // Escalones y la cruz
        new Plano { desde = new Vector3(-92.8f, 1.78f, 4.2f), hasta = new Vector3(-95.4f, 1.83f, 1.6f),
                    giroDesde = new Vector2(2f, 229f), giroHasta = new Vector2(4f, 221f), segundos = 15f,
                    farola = new Vector3(-101f, 6f, -2f) },
    };

    private const float FundidoSegundos = 1.4f;

    private Camera _cam;
    private int _plano;
    private float _t;
    private bool _activoAntes;
    private Light _farola;
    private float _semilla;

    void Awake()
    {
        _cam = GetComponent<Camera>();
        _semilla = Random.value * 100f;
        // Objetivo mas cerrado que el de juego: aplana la perspectiva, como en el cine
        if (_cam != null) _cam.fieldOfView = 42f;
    }

    void LateUpdate()
    {
        bool activo = _cam != null && _cam.enabled;
        if (activo != _activoAntes)
        {
            _activoAntes = activo;
            if (activo) { _plano = 0; _t = 0f; }     // al volver al menu, desde el primer plano
            if (_farola != null) _farola.enabled = activo;
        }
        if (!activo) return;

        Plano p = Planos[_plano];
        _t += Time.unscaledDeltaTime;
        if (_t >= p.segundos)
        {
            _t -= p.segundos;
            _plano = (_plano + 1) % Planos.Length;
            p = Planos[_plano];
        }

        float u = Mathf.SmoothStep(0f, 1f, _t / p.segundos);
        Vector3 pos = Vector3.Lerp(p.desde, p.hasta, u);
        Vector2 giro = Vector2.Lerp(p.giroDesde, p.giroHasta, u);

        // Camara "en mano": un vaiven muy pequeno, que no se note como movimiento sino como vida
        float r = Time.unscaledTime * 0.35f + _semilla;
        pos += new Vector3(Mathf.PerlinNoise(r, 1.3f) - 0.5f, Mathf.PerlinNoise(r, 7.1f) - 0.5f, 0f) * 0.05f;
        giro += new Vector2(Mathf.PerlinNoise(r * 0.8f, 3.7f) - 0.5f, Mathf.PerlinNoise(r * 0.8f, 9.2f) - 0.5f) * 0.9f;

        transform.SetPositionAndRotation(pos, Quaternion.Euler(giro.x, giro.y, 0f));

        // Fundido: sale de negro al empezar cada plano y entra en negro al acabar
        float entrada = 1f - Mathf.Clamp01(_t / FundidoSegundos);
        float salida = Mathf.Clamp01((_t - (p.segundos - FundidoSegundos)) / FundidoSegundos);
        Oscuridad = Mathf.SmoothStep(0f, 1f, Mathf.Max(entrada, salida));

        ColocarFarola(p);
    }

    // Una luz calida y algo temblona al fondo de cada plano: enciende la bruma que la
    // rodea, y lo que queda delante se recorta a contraluz
    private void ColocarFarola(Plano p)
    {
        if (_farola == null)
        {
            var go = new GameObject("FarolaMenu");
            _farola = go.AddComponent<Light>();
            _farola.type = LightType.Point;
            _farola.range = 24f;
            _farola.color = new Color(1f, 0.72f, 0.42f);
            // Con sombras, los pilares y los tejados cortan la luz tambien dentro de la bruma
            _farola.shadows = Plataforma.HayBrumaVolumetrica ? LightShadows.Soft : LightShadows.None;
            go.AddComponent<AjusteLuzBruma>().dispersion = 1.2f;
        }

        _farola.transform.position = p.farola;

        // Parpadeo de bombilla vieja: casi siempre estable, con algun bajon
        float n = Mathf.PerlinNoise(Time.unscaledTime * 3.2f, _semilla);
        float bajon = n < 0.18f ? Mathf.Lerp(0.4f, 1f, n / 0.18f) : 1f;
        _farola.intensity = 37f * bajon;
    }
}
