using UnityEngine;
using UnityEngine.UI;

// Aviso de si estás escondido o no.
//
// POR QUÉ HACE FALTA: sin esto, esconderse es un acto de fe. El escondite exige
// estarse quieto, pero "quieto" es un umbral invisible — no hay forma de saber
// si te has parado lo suficiente. El jugador acabaría creyendo que la mecánica
// no funciona.
//
// Muestra TRES estados, no dos. El intermedio ("te estás moviendo") es el que
// enseña la regla: te dice que el sitio vale y que el problema eres tú.
//
// El estado lo decide el servidor y llega replicado, así que lo que ves aquí es
// literalmente lo que usa la IA para decidir si te dispara.
//
// Se pone en el Canvas; se construye solo (igual que TeamHUD).
public class StealthHUD : MonoBehaviour
{
    [Header("Referencias")]
    public Canvas canvas;

    [Header("Colocacion")]
    [Tooltip("Desde abajo al centro. Por encima de la barra rapida.")]
    public Vector2 anchorPosition = new Vector2(0f, 165f);

    private const string Oculto = "ESCONDIDO", Moviendose = "TE VEN: QUÉDATE QUIETO";

    private RectTransform _panel;
    private Image _linea;
    private CanvasGroup _grupo;
    private float _t;
    private Text _texto;
    private bool _built;

    void Update()
    {
        if (!_built) { TryBuild(); return; }

        var estado = EstadoActual();

        bool visible = estado != PlayerNoise.Sigilo.Descubierto && SalaEspera.EnJuego && !UIState.NetMenuOpen;
        _t = Mathf.MoveTowards(_t, visible ? 1f : 0f, Time.unscaledDeltaTime * 6f);
        if (_panel.gameObject.activeSelf != _t > 0f) _panel.gameObject.SetActive(_t > 0f);
        _grupo.alpha = _t;
        if (!visible) return;

        // El color se lee de reojo, sin tener que leer el texto en mitad de una persecucion
        bool escondido = estado == PlayerNoise.Sigilo.Escondido;
        string texto = escondido ? Oculto : Moviendose;
        if (_escrito != texto) { _escrito = texto; _texto.text = EstiloMenu.Espaciado(texto); }
        _texto.color = _linea.color = escondido ? EstiloHud.Verde : EstiloHud.Ambar;
    }

    private string _escrito;

    private PlayerNoise.Sigilo EstadoActual()
    {
        var local = NetworkPlayer.LocalPlayer;
        if (local == null) return PlayerNoise.Sigilo.Descubierto;

        var ruido = local.GetComponent<PlayerNoise>();
        if (ruido == null) return PlayerNoise.Sigilo.Descubierto;

        return ruido.EstadoSigilo;
    }

    private void TryBuild()
    {
        if (canvas == null)
            canvas = GetComponentInParent<Canvas>() ?? FindFirstObjectByType<Canvas>();
        if (canvas == null) return;

        var abajo = new Vector2(0.5f, 0f);
        _panel = EstiloHud.Nodo("AvisoSigilo", canvas.transform, abajo, anchorPosition, new Vector2(420f, 34f));
        _panel.SetAsFirstSibling();   // nunca por encima de un menu
        _grupo = _panel.gameObject.AddComponent<CanvasGroup>();
        EstiloHud.Caja("Fondo", _panel, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(420f, 34f), EstiloHud.Fondo, EstiloHud.Franja);
        _texto = EstiloHud.Rotulo("Texto", _panel, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(420f, 34f), 16,
                                  TextAnchor.MiddleCenter, EstiloHud.Verde);
        _linea = EstiloHud.Caja("Linea", _panel, abajo, Vector2.zero, new Vector2(240f, 2f), EstiloHud.Verde, EstiloHud.Franja);

        _panel.gameObject.SetActive(false);
        _built = true;
    }
}
