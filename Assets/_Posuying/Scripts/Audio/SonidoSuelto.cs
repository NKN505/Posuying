using System.Collections.Generic;
using UnityEngine;

// Un sonido de Wwise que no pertenece a ningun objeto (un corte, un golpe): suena en
// un punto y se olvida. Los bancos son automaticos, uno por evento: la primera vez hay
// que cargarlo, y por eso conviene llamar antes a Preparar y que el primer golpe no tire.
public static class SonidoSuelto
{
    private static readonly HashSet<string> Cargados = new HashSet<string>();

    // Sin recargar el dominio al darle a Play, lo cargado en la partida anterior ya no vale
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Limpiar() => Cargados.Clear();

    public static void Preparar(params string[] eventos)
    {
        if (!AkUnitySoundEngine.IsInitialized()) return;
        foreach (string evento in eventos)
        {
            if (string.IsNullOrEmpty(evento) || !Cargados.Add(evento)) continue;
            AkBankManager.LoadBank(evento, false, false, AkBankTypeEnum.AkBankType_Event);
            AkUnitySoundEngine.PrepareEvent(AkPreparationType.Preparation_Load, new[] { evento }, 1);
        }
    }

    /// <summary>Lo hace sonar en 'pos'. Con 'padre', el sonido se mueve con el. Devuelve 0 si no ha sonado.
    /// 'segundos': lo que vive el emisor; si el sonido es mas largo, se corta.</summary>
    public static uint Sonar(string evento, Vector3 pos, Transform padre = null, float segundos = 3f)
    {
        if (string.IsNullOrEmpty(evento) || !AkUnitySoundEngine.IsInitialized()) return 0;
        Preparar(evento);
        var go = new GameObject("Sonido_" + evento);
        go.transform.position = pos;
        if (padre != null) go.transform.SetParent(padre, true);
        go.AddComponent<AkGameObj>();
        uint id = AkUnitySoundEngine.PostEvent(evento, go);
        Object.Destroy(go, segundos);
        return id;
    }
}
