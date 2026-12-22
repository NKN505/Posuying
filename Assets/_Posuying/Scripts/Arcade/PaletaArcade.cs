using UnityEngine;

// Todo lo que necesita el modo Arcade para montar un mapa. Lo crea el menu
// Posuying > Arcade. Va en Resources para entrar en las builds.
public class PaletaArcade : ScriptableObject
{
    [Header("Bloques")]
    public BloqueArcade[] bloques;

    [Header("Suelo")]
    public Material terreno;
    [Tooltip("Tinte de la hierba en cada nivel")]
    public Color[] hierbaPorNivel = { Color.white, Color.white, Color.white };

    [Header("Colores de edificio: en cada mapa se reparten al azar")]
    public Material muro;
    public Material[] muros;
    public Material chapa;
    public Material[] chapas;

    [Header("Plantas")]
    public Mesh[] plantas;          // mata de hierba, helecho, arbusto
    public Material hojasPlantas;

    [Header("Llaves")]
    public GameObject[] llaves;

    [Header("Alijo")]
    public GameObject alijo;

    private static PaletaArcade _cargada;
    public static PaletaArcade Cargar()
    {
        if (_cargada == null) _cargada = Resources.Load<PaletaArcade>("Arcade/PaletaArcade");
        return _cargada;
    }
}
