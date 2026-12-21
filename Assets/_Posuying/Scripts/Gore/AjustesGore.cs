using UnityEngine;

// Ajustes del desmembramiento. Vive en Resources/Gore/AjustesGore para poder
// cargarlo sin referencias en la escena; si falta, se usan estos valores.
// Lo crea y lo rellena Posuying > Gore > Montar recursos.
[CreateAssetMenu(menuName = "Posuying/Ajustes de gore", fileName = "AjustesGore")]
public class AjustesGore : ScriptableObject
{
    [Header("General")]
    [Tooltip("Apagado no se corta nada: el golpe mata igual que siempre")]
    public bool activo = true;

    [Header("Recursos")]
    [Tooltip("Carne con la que se cierra el corte (la malla se hace a medida del agujero)")]
    public Material carne;
    [Tooltip("Hueso que asoma en el corte limpio (machete)")]
    public GameObject munonLimpio;
    [Tooltip("Hueso astillado del miembro arrancado (escopeta)")]
    public GameObject munonDesgarrado;
    [Tooltip("Salpicadura en el momento del corte")]
    public GameObject sangreCorte;
    [Tooltip("Chorro que sale del munon durante un rato")]
    public GameObject sangreMunon;

    [Tooltip("Pedazo de carne que salta al arrancar un miembro")]
    public GameObject grumo;
    [Tooltip("Agujero de bala o de perdigon")]
    public Material herida;
    [Tooltip("Herida abierta, con el hueso a la vista")]
    public Material heridaGrande;

    [Tooltip("Machete que cruza la vista al golpear")]
    public GameObject machete;

    [Header("Sonido (Wwise)")]
    public string eventoCorte = "Play_Gore_Corte";

    [Header("Que miembro se corta")]
    [Tooltip("Cuanto puede fallar la reticula por fuera del miembro y aun cortarlo (m)")]
    public float margenApunte = 0.15f;

    [Tooltip("Grados que barre el tajo a cada lado de la reticula")]
    public float arcoTajo = 22f;

    [Header("Vida de cada miembro (parte de la vida maxima del enemigo)")]
    [Tooltip("Dano que aguanta el cuello antes de cortarse. Cortar la cabeza mata.")]
    [Range(0.05f, 1f)] public float vidaCabeza = 0.5f;
    [Range(0.05f, 1f)] public float vidaBrazo = 0.2f;
    [Range(0.05f, 1f)] public float vidaPierna = 0.25f;

    [Header("Enemigo mutilado")]
    [Tooltip("Velocidad que le queda sin ninguna pierna (con una, algo mas)")]
    [Range(0.05f, 1f)] public float velocidadSinPiernas = 0.2f;
    [Tooltip("Dano que le queda sin ningun brazo (con uno, a medio camino)")]
    [Range(0f, 1f)] public float danoSinBrazos = 0.25f;

    [Header("Trozos")]
    [Tooltip("Trozos sueltos a la vez en el mundo; al pasar, se borra el mas viejo")]
    public int maxTrozos = 24;
    [Tooltip("Segundos que dura un trozo en el suelo")]
    public float vidaTrozo = 30f;
    [Tooltip("Densidad para calcular la masa (kg/m3; la carne ronda 1000)")]
    public float densidad = 1000f;
    [Tooltip("Velocidad con la que sale despedido en la direccion del golpe")]
    public float impulso = 3.5f;
    public float impulsoArriba = 2f;
    [Tooltip("Giro al salir despedido (rad/s)")]
    public float giro = 8f;

    [Header("Escopeta: pedazos que saltan")]
    public int grumos = 5;
    public int grumosCabeza = 14;

    [Header("Heridas de bala")]
    [Tooltip("Radio de la mancha de un balazo (m)")]
    public float radioHerida = 0.045f;
    [Tooltip("Radio de la herida abierta (m)")]
    public float radioHeridaGrande = 0.1f;
    [Tooltip("Dos balazos a menos de esto (m) se juntan en una herida abierta")]
    public float juntarHeridas = 0.05f;
    [Tooltip("Heridas a la vez en un enemigo; al pasar, se borra la mas vieja")]
    public int maxHeridas = 14;

    [Header("Munon")]
    [Tooltip("Tamano del hueso respecto al grosor del miembro. 1 = su grosor natural.")]
    public float escalaMunon = 1.1f;

    private static AjustesGore _cargados;

    public static AjustesGore Cargar()
    {
        if (_cargados == null) _cargados = Resources.Load<AjustesGore>("Gore/AjustesGore");
        if (_cargados == null) _cargados = CreateInstance<AjustesGore>();
        return _cargados;
    }
}
