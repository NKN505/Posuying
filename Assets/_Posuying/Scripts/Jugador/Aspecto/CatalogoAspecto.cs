using System.Collections.Generic;
using UnityEngine;

// Lo que se puede personalizar del personaje: trajes, colores y accesorios.
// Lo leen AspectoJugador (para vestir a cada jugador) y la taquilla de la sala
// (para ensenar las opciones). Vive en Resources/Personaje/CatalogoAspecto.
//
// SI SE CAMBIA EL MODELO DEL JUGADOR:
//   1. El modelo nuevo tiene que ser Humanoid: las poses de la sala y los
//      accesorios van por los huesos humanos, no por sus nombres.
//   2. En el prefab del jugador, AspectoJugador > Cuerpo: sus renderers.
//   3. Aqui, en cada traje, el material hecho para el modelo nuevo (las texturas
//      de un modelo no valen para otro). Si se mantienen los ids, a cada jugador
//      le sigue saliendo el traje que tenia elegido.
//   4. Revisar la colocacion de los accesorios sobre sus huesos.
[CreateAssetMenu(menuName = "Posuying/Catalogo de aspecto", fileName = "CatalogoAspecto")]
public class CatalogoAspecto : ScriptableObject
{
    [System.Serializable]
    public class Traje
    {
        [Tooltip("Identificador fijo: es lo que se guarda en la cuenta. No cambiarlo una vez publicado.")]
        public string id;
        public string nombre;
        [Tooltip("Material del cuerpo con este traje. Vacio = el que trae el modelo.")]
        public Material material;
        [Tooltip("Retrato para la taquilla (lo hace Posuying > Personaje > Generar catalogo de aspecto)")]
        public Texture2D icono;
        [Tooltip("Color de la muestra si no hay retrato")]
        public Color muestra = Color.gray;
    }

    [System.Serializable]
    public class ColorUniforme
    {
        public string id;
        public string nombre;
        [Tooltip("Se multiplica por la textura del traje. Mejor tonos apagados: un color puro queda de juguete.")]
        public Color color = Color.white;
    }

    // Cada ranura lleva como mucho un accesorio a la vez
    public enum Ranura { Cabeza = 0, Cara = 1, Espalda = 2 }
    public const int Ranuras = 3;

    [System.Serializable]
    public class Accesorio
    {
        public string id;
        public string nombre;
        public Ranura ranura;
        public GameObject prefab;
        [Tooltip("Hueso humano del que cuelga")]
        public HumanBodyBones hueso = HumanBodyBones.Head;
        [Tooltip("Colocacion respecto al hueso")]
        public Vector3 posicion;
        public Vector3 rotacion;
        public Vector3 escala = Vector3.one;
    }

    public Traje[] trajes = new Traje[0];
    public ColorUniforme[] colores = new ColorUniforme[0];
    [Tooltip("Vacio de momento: el sistema esta listo para cuando haya modelos (cascos, mochilas...)")]
    public Accesorio[] accesorios = new Accesorio[0];

    [Header("Sala de espera")]
    [Tooltip("Animaciones de reposo (Humanoid) con las que se ve a los jugadores en la sala")]
    public AnimationClip[] posesSala = new AnimationClip[0];

    private static CatalogoAspecto _cargado;

    public static CatalogoAspecto Instancia
    {
        get
        {
            if (_cargado == null) _cargado = Resources.Load<CatalogoAspecto>("Personaje/CatalogoAspecto");
            return _cargado;
        }
    }

    public int IndiceTraje(string id) => Buscar(trajes, t => t.id == id);
    public int IndiceColor(string id) => Buscar(colores, c => c.id == id);
    public int IndiceAccesorio(string id) => Buscar(accesorios, a => a.id == id);

    public Traje TrajeEn(int i) => i >= 0 && i < trajes.Length ? trajes[i] : null;
    public ColorUniforme ColorEn(int i) => i >= 0 && i < colores.Length ? colores[i] : null;
    public Accesorio AccesorioEn(int i) => i >= 0 && i < accesorios.Length ? accesorios[i] : null;

    /// <summary>Indices de los accesorios de una ranura, en el orden del catalogo.</summary>
    public List<int> AccesoriosDe(Ranura ranura)
    {
        var lista = new List<int>();
        for (int i = 0; i < accesorios.Length; i++)
            if (accesorios[i] != null && accesorios[i].prefab != null && accesorios[i].ranura == ranura) lista.Add(i);
        return lista;
    }

    private static int Buscar<T>(T[] lista, System.Predicate<T> vale)
    {
        if (lista == null) return -1;
        for (int i = 0; i < lista.Length; i++)
            if (lista[i] != null && vale(lista[i])) return i;
        return -1;
    }
}
