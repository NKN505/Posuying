using UnityEngine;

// Los arboles del bosque: varios distintos de cada tipo, hechos por codigo con el menu
// Posuying > Entorno > Generar arboles (Editor/GenerarArboles.cs). Los dibuja Bosque.cs,
// tanto en el pinar de Historia como en los mapas del modo Arcade.
public class ArbolesDatos : ScriptableObject
{
    [Tooltip("El arbol de cerca, uno por variante")]
    public Mesh[] mallas;
    [Tooltip("Ancho y alto de la foto de cada variante, en metros")]
    public Vector2[] tamFoto;
    [Tooltip("Cuanto queda enterrado (metros)")]
    public float enterrado = 0.4f;

    [Tooltip("Variantes de cada tipo (alto, medio, joven, seco): la primera y cuantas hay")]
    public int[] primera, cuantas;

    [Tooltip("Cuadrado de dos triangulos para los de lejos")]
    public Mesh tarjeta;
    public Material cerca, lejos;
}
