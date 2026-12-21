using System.Collections.Generic;
using UnityEngine;

// Caja que fuerza la musica de una zona: un interior ESPECIAL (la estacion de
// comunicaciones...) y/o otra identidad (Urbano, Pueblo, Militar).
//
// Sin cajas, la musica sale sola: la identidad por el tercio y el lugar por si
// hay techo encima (calle o interior comun). Solo hace falta poner una donde
// se quiera algo distinto.
//
// Como ZonaTercio, no es un collider (no se come raycasts): solo se comprueba
// si el jugador esta dentro.
public class ZonaMusical : MonoBehaviour
{
    public static readonly List<ZonaMusical> Todas = new List<ZonaMusical>();

    public enum Lugar { SinCambiar, Calle, Interior, Especial }
    public enum Identidad { SinCambiar, Urbano, Pueblo, Militar }

    public Lugar lugar = Lugar.Especial;
    public Identidad identidad = Identidad.SinCambiar;
    [Tooltip("Si dos cajas se solapan, gana la de mas prioridad")]
    public int prioridad = 0;
    [Tooltip("Tamano de la caja en metros, en el espacio local de este objeto")]
    public Vector3 tamano = new Vector3(10f, 6f, 10f);

    void OnEnable() => Todas.Add(this);
    void OnDisable() => Todas.Remove(this);

    public bool Contiene(Vector3 posicion)
    {
        Vector3 local = transform.InverseTransformPoint(posicion);
        return Mathf.Abs(local.x) <= tamano.x * 0.5f
            && Mathf.Abs(local.y) <= tamano.y * 0.5f
            && Mathf.Abs(local.z) <= tamano.z * 0.5f;
    }

    /// <summary>La caja de mas prioridad que contiene el punto, o null.</summary>
    public static ZonaMusical En(Vector3 posicion)
    {
        ZonaMusical mejor = null;
        foreach (var z in Todas)
            if (z != null && z.Contiene(posicion) && (mejor == null || z.prioridad > mejor.prioridad))
                mejor = z;
        return mejor;
    }

    void OnDrawGizmos()
    {
        Gizmos.color = new Color(0.75f, 0.4f, 1f, 0.8f);
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.DrawWireCube(Vector3.zero, tamano);
    }
}
