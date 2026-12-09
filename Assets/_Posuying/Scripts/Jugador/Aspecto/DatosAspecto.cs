using UnityEngine;

// Lo que lleva puesto un jugador: indices del CatalogoAspecto.
//
// Por la red viaja empaquetado en un solo numero (ulong): un byte por campo.
// Los indices valen porque todos los jugadores tienen la misma build (la sala lo
// comprueba con la huella). Lo que se GUARDA son los ids (PreferenciasAspecto):
// asi reordenar el catalogo no cambia lo que tenia elegido cada uno.
public struct DatosAspecto : System.IEquatable<DatosAspecto>
{
    public const int Ninguno = -1;

    public int traje;
    public int color;
    // Uno por ranura (CatalogoAspecto.Ranura); -1 = nada
    public int cabeza, cara, espalda;

    public static DatosAspecto PorDefecto => new DatosAspecto
    {
        traje = 0, color = 0, cabeza = Ninguno, cara = Ninguno, espalda = Ninguno
    };

    public int Accesorio(CatalogoAspecto.Ranura ranura)
    {
        switch (ranura)
        {
            case CatalogoAspecto.Ranura.Cabeza: return cabeza;
            case CatalogoAspecto.Ranura.Cara:   return cara;
            default:                            return espalda;
        }
    }

    public DatosAspecto ConAccesorio(CatalogoAspecto.Ranura ranura, int indice)
    {
        var d = this;
        switch (ranura)
        {
            case CatalogoAspecto.Ranura.Cabeza: d.cabeza = indice; break;
            case CatalogoAspecto.Ranura.Cara:   d.cara = indice; break;
            default:                            d.espalda = indice; break;
        }
        return d;
    }

    /// <summary>Lo deja dentro del catalogo: un indice que no existe pasa a ser el primero (o nada).</summary>
    public DatosAspecto Validado(CatalogoAspecto catalogo)
    {
        var d = this;
        if (catalogo == null) return d;
        if (catalogo.TrajeEn(d.traje) == null) d.traje = 0;
        if (catalogo.ColorEn(d.color) == null) d.color = 0;
        d.cabeza = AccesorioValido(catalogo, d.cabeza, CatalogoAspecto.Ranura.Cabeza);
        d.cara = AccesorioValido(catalogo, d.cara, CatalogoAspecto.Ranura.Cara);
        d.espalda = AccesorioValido(catalogo, d.espalda, CatalogoAspecto.Ranura.Espalda);
        return d;
    }

    private static int AccesorioValido(CatalogoAspecto catalogo, int i, CatalogoAspecto.Ranura ranura)
    {
        var a = catalogo.AccesorioEn(i);
        return a != null && a.prefab != null && a.ranura == ranura ? i : Ninguno;
    }

    // ---------- Por la red ----------

    public ulong Empaquetar()
    {
        return Byte(traje) | (Byte(color) << 8) | (Byte(cabeza + 1) << 16) |
               (Byte(cara + 1) << 24) | (Byte(espalda + 1) << 32);
    }

    public static DatosAspecto Desempaquetar(ulong v)
    {
        return new DatosAspecto
        {
            traje = (int)(v & 0xFF),
            color = (int)((v >> 8) & 0xFF),
            cabeza = (int)((v >> 16) & 0xFF) - 1,
            cara = (int)((v >> 24) & 0xFF) - 1,
            espalda = (int)((v >> 32) & 0xFF) - 1
        };
    }

    private static ulong Byte(int v) => (ulong)Mathf.Clamp(v, 0, 255);

    public bool Equals(DatosAspecto o) =>
        traje == o.traje && color == o.color && cabeza == o.cabeza && cara == o.cara && espalda == o.espalda;

    public override bool Equals(object o) => o is DatosAspecto d && Equals(d);
    public override int GetHashCode() => (int)(Empaquetar() ^ (Empaquetar() >> 32));
}
