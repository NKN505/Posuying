using UnityEngine;
using UnityEngine.UI;

// Contador de fotogramas por segundo, arriba a la derecha.
// Se enciende y se apaga desde Opciones > Graficos.
//
// Se pone en el Canvas; se construye solo.
public class FpsCounter : MonoBehaviour
{
    [Header("Referencias")]
    public Canvas canvas;

    [Header("Colocacion")]
    [Tooltip("Separacion desde la esquina superior derecha")]
    public Vector2 anchorPosition = new Vector2(-20f, -20f);

    [Header("Comportamiento")]
    [Tooltip("Cada cuanto se refresca el numero (para que no parpadee)")]
    public float refreshInterval = 0.25f;

    private Text _text;
    private float _accumulated;
    private int _frames;
    private float _timer;
    private bool _built;

    void Update()
    {
        if (!_built)
        {
            TryBuild();
            return;
        }

        bool show = GameSettings.ShowFps;
        if (_text.gameObject.activeSelf != show)
            _text.gameObject.SetActive(show);

        if (!show) return;
        // En movil, a la izquierda del boton de pausa
        _text.rectTransform.anchoredPosition = anchorPosition + new Vector2(ControlesTactiles.Activos ? -130f : 0f, 0f);

        _accumulated += Time.unscaledDeltaTime;
        _frames++;
        _timer += Time.unscaledDeltaTime;

        if (_timer < refreshInterval) return;

        float fps = _frames / _accumulated;
        _text.text = Mathf.RoundToInt(fps) + " FPS";

        // Discreto si va fino, amarillo si regular, rojo si va mal
        _text.color = fps >= 55f ? EstiloHud.Suave : fps >= 30f ? EstiloHud.Ambar : EstiloHud.Rojo;

        _accumulated = 0f;
        _frames = 0;
        _timer = 0f;
    }

    private void TryBuild()
    {
        if (canvas == null)
            canvas = GetComponentInParent<Canvas>() ?? FindFirstObjectByType<Canvas>();

        if (canvas == null) return;

        GameObject go = new GameObject("ContadorFPS", typeof(RectTransform));
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.SetParent(canvas.transform, false);
        rt.anchorMin = rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(1f, 1f);
        rt.anchoredPosition = anchorPosition;
        rt.sizeDelta = new Vector2(140f, 28f);

        _text = go.AddComponent<Text>();
        EstiloHud.Vestir(_text, 15, TextAnchor.UpperRight, EstiloHud.Suave);
        _text.text = "";

        _built = true;
    }
}
