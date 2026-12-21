using System.Collections.Generic;
using UnityEngine;

// Un miembro cortado que vuela y se queda en el suelo. Es solo visual y de
// cada maquina: no viaja por la red. Se borra a los 'vidaTrozo' segundos o
// antes, si ya hay demasiados en el mundo.
public class TrozoGore : MonoBehaviour
{
    private static readonly List<TrozoGore> Vivos = new List<TrozoGore>();

    // Mallas creadas para este trozo: se liberan con el
    public readonly List<Mesh> mallas = new List<Mesh>();

    public void Registrar(AjustesGore ajustes)
    {
        Vivos.RemoveAll(t => t == null);
        Vivos.Add(this);
        while (Vivos.Count > Mathf.Max(1, ajustes.maxTrozos))
        {
            var viejo = Vivos[0];
            Vivos.RemoveAt(0);
            if (viejo != null) Destroy(viejo.gameObject);
        }
        Destroy(gameObject, ajustes.vidaTrozo);
    }

    private void OnDestroy()
    {
        Vivos.Remove(this);
        foreach (var m in mallas) if (m != null) Destroy(m);
    }
}
