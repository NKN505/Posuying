using UnityEngine;

// Un bloque del modo Arcade: una parcela ya montada (edificios y objetos) que el
// generador coloca y gira por el mapa. Los crea Posuying > Arcade > Generar bloques
// (Editor/GenerarBloquesArcade.cs), que tambien calcula las listas de abajo.
public class BloqueArcade : MonoBehaviour
{
    public enum Uso { Normal = 0, Inicio = 1, Salida = 2 }
    public enum Suelo { Hierba = 0, Tierra = 1, Asfalto = 2 }

    [System.Serializable]
    public struct Caja
    {
        public Vector3 centro, tamano;
    }

    public Uso uso = Uso.Normal;
    [Tooltip("Ocupa dos parcelas seguidas (a lo largo de X)")]
    public bool doble;
    [Tooltip("Cuanto sale en cada nivel: 1 urbano, 2 pueblo, 3 militar. 0 = no sale")]
    public Vector3 pesoPorNivel = Vector3.one;
    public Suelo suelo = Suelo.Tierra;
    [Tooltip("Pinos y arbustos en lo que queda libre (0 = ninguno, 1 = bosque)")]
    [Range(0f, 1f)] public float vegetacion = 0.2f;

    [Header("Calculado al generar el bloque (no tocar)")]
    [Tooltip("Lo que estorba el paso: los enemigos lo rodean")]
    public Caja[] obstaculos = new Caja[0];
    [Tooltip("Sitios despejados a los que se llega desde la calle: llaves y enemigos")]
    public Vector3[] libres = new Vector3[0];
}
