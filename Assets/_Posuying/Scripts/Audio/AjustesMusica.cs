using UnityEngine;

// Ajustes de la musica adaptativa (MusicaAdaptativa). Vive en
// Resources/Musica/AjustesMusica; si no existe se usan estos valores.
//
// Los nombres tienen que coincidir con los del proyecto de Wwise:
//   States  Musica_Estado    = Exploracion, Alerta, Combate, Peligro
//           Musica_Identidad = Urbano, Pueblo, Militar
//           Musica_Lugar     = Calle, Interior, Especial
//   Events  Play_Musica, Stop_Musica
[CreateAssetMenu(menuName = "Posuying/Ajustes de musica", fileName = "AjustesMusica")]
public class AjustesMusica : ScriptableObject
{
    [Header("Wwise")]
    public string eventoPlay = "Play_Musica";
    public string eventoStop = "Stop_Musica";
    [Tooltip("Milisegundos de fundido al parar la musica (volver al menu)")]
    public int fundidoStopMs = 2500;
    public string grupoEstado = "Musica_Estado";
    public string grupoIdentidad = "Musica_Identidad";
    public string grupoLugar = "Musica_Lugar";

    [Header("Escenas con musica")]
    public string[] escenas = { "Mapa" };

    [Header("Identidad por tercio (1, 2, 3)")]
    public string[] identidadPorTercio = { "Urbano", "Pueblo", "Militar" };

    [Header("Peligro")]
    [Range(0f, 1f)]
    [Tooltip("Por debajo de esta fraccion de vida suena Peligro (o abatido)")]
    public float umbralVida = 0.3f;
    [Range(0f, 0.5f)]
    [Tooltip("Vida de mas (fraccion) que hace falta para salir de Peligro, para que no rebote en el limite")]
    public float margenVida = 0.08f;
    [Tooltip("Segundos con la vida por encima del umbral antes de bajar a Combate")]
    public float salidaPeligro = 4f;

    [Header("Combate")]
    [Tooltip("Un enemigo vivo, a la vista y a menos de esto = combate (tras una pared solo es alerta)")]
    public float radioCombate = 9f;
    [Tooltip("Segundos seguidos con el enemigo encima antes de contar como combate. Atacar o recibir dano es inmediato")]
    public float confirmarCombate = 0.75f;
    [Tooltip("Segundos que cuenta como combate tras disparar, golpear o recibir dano")]
    public float memoriaCombate = 6f;
    [Tooltip("Segundos sin nada de combate antes de bajar a Alerta")]
    public float salidaCombate = 8f;

    [Header("Alerta")]
    [Tooltip("Un enemigo vivo a la vista y a menos de esto = alerta")]
    public float radioAlerta = 28f;
    [Tooltip("Segundos de Alerta (anticipacion) antes de pasar a Combate solo por cercania")]
    public float minimoAlerta = 2.5f;
    [Tooltip("Segundos de calma antes de volver a Exploracion")]
    public float salidaAlerta = 15f;

    [Header("Naturalidad")]
    [Tooltip("Cada seccion suena al menos esto antes de bajar a la siguiente (mas que los fundidos de Wwise)")]
    public float minimoSeccion = 8f;

    [Header("Lugar")]
    [Tooltip("Segundos seguidos en un lugar nuevo antes de cambiar la musica (evita cambios en puertas)")]
    public float confirmarLugar = 1.5f;
    [Tooltip("Lo mismo al cruzar de un tercio a otro")]
    public float confirmarIdentidad = 2.5f;

    private static AjustesMusica _cargados;

    public static AjustesMusica Cargar()
    {
        if (_cargados == null) _cargados = Resources.Load<AjustesMusica>("Musica/AjustesMusica");
        if (_cargados == null) _cargados = CreateInstance<AjustesMusica>();
        return _cargados;
    }
}
