using UnityEngine;

// Datos del bosque que rodea el mapa: los genera el menu Posuying > Entorno > Generar
// bosque (Editor/GenerarBosque.cs) y los dibuja Bosque.cs al jugar.
//
// Se guarda en Resources/Bosque para que entre en todas las builds sin tocar la escena.
public class BosqueDatos : ScriptableObject
{
    [Tooltip("Escena en la que aparece el bosque")]
    public string escena = "Mapa";

    [Header("Mallas y materiales")]
    public Mesh suelo;                       // el suelo de bosque alrededor del mapa
    public Mesh[] pinosCerca;                // un tipo de pino por elemento (detallado)
    public Mesh[] pinosLejos;                // los mismos, con muy pocas caras
    public Material tronco, hojas, materialSuelo;

    [Header("Arboles (todos los arrays tienen la misma longitud)")]
    public Vector3[] posicion;
    public float[] rumbo;                    // giro en grados
    public float[] escala;
    public byte[] tipo;                      // indice en pinosCerca / pinosLejos

    [Header("Troceado para dibujar solo los cercanos")]
    public Vector2 origenTrozos;
    public float tamTrozo = 32f;
    public int trozosX, trozosZ;
    public int[] inicioTrozo;                // arboles ordenados por trozo: [inicio, inicio del siguiente)
}
