using UnityEngine;

// Los valores del aspecto del juego (ver AspectoVisual.cs). Se tocan en el Inspector:
// Assets/_Posuying/Resources/Aspecto/AjustesAspecto. Se ven al momento, tambien jugando.
//
// PROVISIONAL: con "activo" apagado todo se ve como antes de este shader.
[CreateAssetMenu(menuName = "Posuying/Ajustes de aspecto", fileName = "AjustesAspecto")]
public class AjustesAspecto : ScriptableObject
{
    [Tooltip("Apagado, el juego se ve como antes")]
    public bool activo = true;
    [Tooltip("Escenas en las que se aplica")]
    public string[] escenas = { "Mapa" };

    [Header("Superficies (solo lo que esta a cielo abierto)")]
    [Range(0f, 1f)] public float humedad = 0.8f;
    [Tooltip("Parte del asfalto y del barro cubierta de charcos")]
    [Range(0f, 0.6f)] public float charcos = 0.22f;
    [Tooltip("Suciedad en la parte baja de las paredes")]
    [Range(0f, 1f)] public float suciedad = 0.7f;
    [Tooltip("Chorretones que bajan por las paredes")]
    [Range(0f, 1f)] public float chorretones = 0.6f;

    [Header("Imagen")]
    [Tooltip("Tinte de lo oscuro. Solo cambia el color, no lo que se ve: el brillo se compensa")]
    public Color sombras = new Color(0.955f, 1f, 1.06f);
    [Tooltip("Tinte de las luces")]
    public Color luces = new Color(1.05f, 1f, 0.92f);
    [Range(0f, 1f)] public float grano = 0.22f;
    [Tooltip("Aclara u oscurece la imagen, en pasos de camara. Para igualar con el aspecto anterior")]
    [Range(-1f, 1f)] public float exposicion = 0f;

    [Header("Enemigos, jugadores, armas y objetos")]
    [Tooltip("Filo de luz de luna que los separa del fondo. 0 = sin borde")]
    [Range(0f, 2f)] public float borde = 0.35f;
    public Color colorBorde = new Color(0.62f, 0.76f, 1f);
    [Tooltip("Mas alto, mas fino")]
    [Range(1f, 8f)] public float finuraBorde = 3.5f;
    [Tooltip("Metros a los que ya no se ve: que no delate a los que estan lejos a oscuras")]
    public float alcanceBorde = 22f;

    [System.Serializable]
    public struct Sustituto { public Material original, sustituto; }
    [Tooltip("Materiales que desentonan y por cual se cambian al aparecer el enemigo")]
    public Sustituto[] sustitutos = new Sustituto[0];
}
