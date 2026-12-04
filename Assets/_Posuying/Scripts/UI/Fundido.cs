using UnityEngine;
using UnityEngine.UI;

// Fundido a negro de toda la pantalla, por encima de cualquier interfaz.
// Se crea solo la primera vez que se usa y vive toda la sesion.
//
//   Fundido.DesdeNegro(1f)      corte a negro y aparece en 1 s (al empezar la partida)
//   Fundido.Oscurecer(0.35f)    va a negro y se queda (antes de cambiar de escena o de vista)
//   Fundido.Aclarar(0.8f)       de donde este a transparente
public class Fundido : MonoBehaviour
{
    private static Fundido _instancia;

    private CanvasGroup _grupo;
    private float _desde, _hasta, _duracion, _t = 1f;

    /// <summary>Lo negra que esta la pantalla ahora (0 = nada, 1 = negro).</summary>
    public static float Opacidad => _instancia != null ? _instancia._grupo.alpha : 0f;

    private static Fundido Instancia
    {
        get
        {
            if (_instancia != null) return _instancia;

            var go = new GameObject("Fundido");
            DontDestroyOnLoad(go);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32000;   // encima de todo
            _instancia = go.AddComponent<Fundido>();
            _instancia._grupo = go.AddComponent<CanvasGroup>();
            _instancia._grupo.alpha = 0f;
            _instancia._grupo.blocksRaycasts = false;
            _instancia._grupo.interactable = false;

            var negro = new GameObject("Negro", typeof(RectTransform)).GetComponent<RectTransform>();
            negro.SetParent(go.transform, false);
            negro.anchorMin = Vector2.zero;
            negro.anchorMax = Vector2.one;
            negro.offsetMin = negro.offsetMax = Vector2.zero;
            var img = negro.gameObject.AddComponent<Image>();
            img.color = new Color(0.01f, 0.01f, 0.015f, 1f);
            img.raycastTarget = false;
            return _instancia;
        }
    }

    public static void Oscurecer(float segundos) => Instancia.Ir(1f, segundos);
    public static void Aclarar(float segundos) => Instancia.Ir(0f, segundos);

    public static void DesdeNegro(float segundos)
    {
        Instancia._grupo.alpha = 1f;
        Instancia.Ir(0f, segundos);
    }

    private void Ir(float hasta, float segundos)
    {
        _desde = _grupo.alpha;
        _hasta = hasta;
        _duracion = Mathf.Max(0.01f, segundos);
        _t = 0f;
    }

    void Update()
    {
        if (_t >= 1f) return;
        _t = Mathf.Min(1f, _t + Time.unscaledDeltaTime / _duracion);
        // Suave al empezar y al acabar
        _grupo.alpha = Mathf.Lerp(_desde, _hasta, Mathf.SmoothStep(0f, 1f, _t));
    }
}
