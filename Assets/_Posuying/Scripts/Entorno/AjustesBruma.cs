using UnityEngine;

// Los valores de la bruma (ver Bruma.cs). Es un asset para poder tocarlos desde el
// Inspector sin abrir la escena: Assets/_Posuying/Resources/Bruma/AjustesBruma.
// Los cambios se ven al momento, tambien con el juego en marcha.
//
// Lo que elige cada jugador (calidad y densidad) esta en Opciones > Graficos.
[CreateAssetMenu(menuName = "Posuying/Ajustes de bruma", fileName = "AjustesBruma")]
public class AjustesBruma : ScriptableObject
{
    [Tooltip("Apaga toda la bruma y deja la niebla que tenga guardada la escena")]
    public bool activa = true;
    [Tooltip("Escenas en las que hay bruma")]
    public string[] escenas = { "Mapa" };

    [Header("Hasta donde se ve")]
    [Tooltip("Metros a los que las cosas se pierden del todo cuando la bruma esta mas abierta")]
    public float visibilidadMaxima = 42f;
    [Tooltip("Metros a los que se pierden cuando se cierra")]
    public float visibilidadMinima = 24f;
    [Tooltip("Segundos, mas o menos, que tarda en pasar de abierta a cerrada")]
    public float segundosDeCambio = 45f;

    [Header("Color")]
    public Color color = new Color(0.115f, 0.13f, 0.155f);
    [Tooltip("Sin volumen (web y calidad \"Sin volumen\"), el cielo se tapa con el color de la bruma: " +
             "la niebla normal no le afecta y se veria la luna nitida detras de edificios ya perdidos")]
    public bool taparCielo = true;

    [Header("Volumen: la forma")]
    [Tooltip("Que parte de la bruma se nota ya de cerca. El resto se acumula a lo lejos: con poco, " +
             "lo que se tiene al lado se ve limpio")]
    [Range(0f, 1f)] public float cerca = 0.2f;
    [Tooltip("Metros hacia arriba en los que se va aclarando. Con poco, asoman el cielo y la luna")]
    public float altura = 10f;
    [Tooltip("Capa espesa pegada al suelo (0 = no hay)")]
    [Range(0f, 4f)] public float rasDeSuelo = 1f;
    [Tooltip("Metros de grosor de esa capa")]
    public float grosorRas = 0.6f;
    [Tooltip("Metros que miden los bancos de bruma")]
    public float tamanoBancos = 44f;
    [Tooltip("Metros que miden los jirones, mas pequenos (calidad Media y Alta)")]
    public float tamanoJirones = 15f;
    [Tooltip("0 = todo igual de espeso; 1 = claros y bancos muy marcados")]
    [Range(0f, 1f)] public float contraste = 0.9f;
    [Tooltip("Cuanto pesan los jirones frente a los bancos")]
    [Range(0f, 1f)] public float jirones = 0.4f;
    [Tooltip("Metros por segundo a los que se mueve")]
    public Vector3 viento = new Vector3(0.5f, 0f, 0.25f);

    [Header("Volumen: la luz")]
    [Tooltip("Cuanto ilumina la luna la bruma (con sombras: rayos entre edificios). 0 = nada")]
    [Range(0f, 1f)] public float luzDeLuna = 0.2f;
    [Tooltip("0 = brilla igual por todos lados. Cerca de 1 = solo mirando hacia la luna")]
    [Range(0f, 0.9f)] public float concentracionLuna = 0.6f;
    [Tooltip("Cuanto se nota que un banco tiene un lado claro y otro oscuro")]
    [Range(0f, 2f)] public float relieve = 0.8f;
    [Tooltip("Cuanto brilla en la bruma el haz de linternas y demas focos")]
    [Range(0f, 1f)] public float brilloFocos = 0.03f;
    [Tooltip("Cuanto brillan en la bruma farolas, bombillas y demas luces puntuales")]
    [Range(0f, 1f)] public float brilloPuntuales = 0.03f;
    [Tooltip("0 = el haz brilla igual desde cualquier lado. Cerca de 1 = solo " +
             "brilla mirando hacia la luz")]
    [Range(0f, 0.9f)] public float concentracion = 0.5f;
    [Tooltip("La linterna de quien mira, frente a las demas. Con mucho sale un circulo blanco que " +
             "tapa a los enemigos")]
    [Range(0f, 1f)] public float linternaPropia = 0.09f;
    [Tooltip("En el plato de la sala de espera, por cuanto se multiplica el brillo de los focos")]
    [Range(0f, 2f)] public float brilloPlato = 0.3f;
    [Tooltip("Y lo que se concentra")]
    [Range(0f, 0.9f)] public float concentracionPlato = 0.3f;
    [Tooltip("El cielo que asoma por encima de la bruma")]
    public Color cielo = new Color(0.06f, 0.07f, 0.1f);
    [Tooltip("Brillo de la luna en el cielo (0 = no se ve)")]
    [Range(0f, 10f)] public float brilloLuna = 4f;

    [Header("Volumen: bajo techo")]
    [Tooltip("Cuanta bruma entra en los edificios, frente a la calle")]
    [Range(0f, 1f)] public float brumaDentro = 0.5f;
    [Tooltip("Cuanta luz del cielo tiene ahi dentro")]
    [Range(0f, 1f)] public float luzDentro = 0.5f;

    [Header("Rendimiento")]
    [Tooltip("No dibujar lo que queda mas alla de la bruma (de todas formas no se ve)")]
    public bool recortarDistancia = true;
    [Tooltip("Pasos por pixel en calidad Baja, Media y Alta (Opciones > Graficos)")]
    public Vector3Int pasos = new Vector3Int(16, 28, 48);
}
