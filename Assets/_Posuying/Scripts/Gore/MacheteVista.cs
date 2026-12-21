using UnityEngine;

// El machete que se ve al golpear, solo en la pantalla de quien golpea. Aparece,
// cruza la vista en la direccion del tajo y desaparece. No hace dano: eso es de
// PlayerCombat.
public class MacheteVista : MonoBehaviour
{
    private const float Duracion = 0.3f;
    private const float Arco = 65f;                 // grados a cada lado del frente
    private static readonly Vector3 Puno = new Vector3(0.1f, -0.2f, 0.36f);

    private static MacheteVista _actual;
    private Vector3 _tajo;
    private float _t;

    /// <summary>'tajo' en el espacio de la camara: (1,0,0) es de izquierda a derecha.</summary>
    public static void Tajo(Camera camara, Vector3 tajo)
    {
        var prefab = AjustesGore.Cargar().machete;
        if (camara == null || prefab == null) return;
        if (_actual == null || _actual.transform.parent != camara.transform)
        {
            if (_actual != null) Destroy(_actual.gameObject);
            _actual = Instantiate(prefab, camara.transform).AddComponent<MacheteVista>();
        }
        _actual._tajo = tajo.normalized;
        _actual._t = 0f;
        _actual.gameObject.SetActive(true);
        _actual.Colocar();
    }

    private void Update()
    {
        _t += Time.deltaTime / Duracion;
        if (_t >= 1f) { gameObject.SetActive(false); return; }
        Colocar();
    }

    private void Colocar()
    {
        // Rapido en el centro, que es donde corta
        float s = Mathf.SmoothStep(0f, 1f, _t);
        float angulo = Mathf.Lerp(-Arco, Arco, s) * Mathf.Deg2Rad;
        Vector3 hoja = Vector3.forward * Mathf.Cos(angulo) + _tajo * Mathf.Sin(angulo);
        Vector3 avance = _tajo * Mathf.Cos(angulo) - Vector3.forward * Mathf.Sin(angulo);
        transform.localPosition = Puno + _tajo * Mathf.Lerp(-0.12f, 0.12f, s) + Vector3.forward * 0.08f * Mathf.Cos(angulo);
        // La hoja (+Y) apunta por el arco y el filo (+X) va por delante
        transform.localRotation = Quaternion.LookRotation(Vector3.Cross(avance, hoja), hoja);
    }
}
