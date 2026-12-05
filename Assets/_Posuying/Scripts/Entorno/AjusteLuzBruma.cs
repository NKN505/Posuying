using UnityEngine;

// Cuanto se ve el haz de ESTA luz en la bruma volumetrica (Bruma le pone a cada
// luz el mismo brillo en el aire; con esto se le sube o se le baja a una).
// Sirve, por ejemplo, para que los contraluces del plato de la sala perfilen a
// los jugadores sin llenar de resplandor la parte de arriba de la pantalla.
[DisallowMultipleComponent]
public class AjusteLuzBruma : MonoBehaviour
{
    [Tooltip("1 = como las demas; 0 = su haz no se ve en el aire")]
    [Range(0f, 2f)] public float dispersion = 1f;
}
