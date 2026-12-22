using UnityEngine;

// Sonidos del cuerpo a cuerpo (Wwise, carpeta Gore): el silbido del machete al lanzarlo
// y, cuando llega, el tajo en la carne con la sangre que salpica, o el empujon.
// Cada evento elige una variante al azar, asi que casi nunca suenan dos golpes iguales.
public static class SonidoGolpe
{
    private const string Aire = "Play_Machete_Aire", Corte = "Play_Machete_Corte",
                         Salpicadura = "Play_Machete_Salpicadura", Empujon = "Play_Machete_Empujon";

    public static void Preparar() => SonidoSuelto.Preparar(Aire, Corte, Salpicadura, Empujon);

    /// <summary>Al empezar el movimiento. 'padre': quien lo da, para que el sonido vaya con el.</summary>
    public static void Lanzar(Vector3 donde, Transform padre) => SonidoSuelto.Sonar(Aire, donde, padre);

    /// <summary>Cuando el golpe da en alguien.</summary>
    public static void Acertar(Vector3 donde, bool empujon)
    {
        SonidoSuelto.Sonar(empujon ? Empujon : Corte, donde);
        if (!empujon && GameSettings.Gore > 0) SonidoSuelto.Sonar(Salpicadura, donde);
    }
}
