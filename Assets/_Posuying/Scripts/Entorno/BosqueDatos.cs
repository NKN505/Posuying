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
    public ArbolesDatos arboles;             // los arboles, si esto es un bosque
    public Mesh[] pinosCerca;                // si son plantas: una malla por tipo...
    public Mesh[] pinosLejos;                // ...y la de lejos (puede faltar)
    public Material tronco, hojas, materialSuelo;

    [Header("Arboles (todos los arrays tienen la misma longitud)")]
    public Vector3[] posicion;
    public float[] rumbo;                    // giro en grados
    public float[] escala;
    public byte[] tipo;                      // alto, medio, joven o seco; o indice en pinosCerca

    [Header("Troceado para dibujar solo los cercanos")]
    public Vector2 origenTrozos;
    public float tamTrozo = 32f;
    public int trozosX, trozosZ;
    public int[] inicioTrozo;                // arboles ordenados por trozo: [inicio, inicio del siguiente)
}
