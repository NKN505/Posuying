using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Avisos que aparecen arriba en pantalla y se desvanecen solos
// ("Alex se ha unido a la partida", "Alex ha caido"...).
//
// Se pone en el Canvas. Desde cualquier sitio: Notifications.Show("texto");
public class Notifications : MonoBehaviour
{
    public static Notifications Instance { get; private set; }

    [Header("Comportamiento")]
    public int maxMessages = 5;
    public float duration = 5f;
    public float fadeTime = 1f;

    public Canvas canvas;

    private class Message
    {
        public Text text;
        public CanvasGroup grupo;
        public float y;
        public float bornTime;
    }

    private readonly List<Message> _messages = new List<Message>();
    private RectTransform _container;
    private bool _built;

    void Awake()
    {
        Instance = this;
    }

    void Update()
    {
        if (!_built)
        {
            TryBuild();
            return;
        }

        // Desvanecer y retirar los caducados
        for (int i = _messages.Count - 1; i >= 0; i--)
        {
            Message m = _messages[i];
            float age = Time.time - m.bornTime;

            if (age >= duration)
            {
                Destroy(m.grupo.gameObject);
                _messages.RemoveAt(i);
                continue;
            }

            float remaining = duration - age;
            float alpha = remaining < fadeTime ? remaining / fadeTime : 1f;

            // Entra deslizandose y se coloca en su sitio con suavidad
            float entrada = EstiloMenu.Frenada(age / 0.35f);
            m.grupo.alpha = alpha * entrada;
            m.y = Mathf.Lerp(m.y, -i * Alto, 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime));
            ((RectTransform)m.grupo.transform).anchoredPosition = new Vector2((1f - entrada) * -30f, m.y);
        }

        // Debajo del objetivo y, si lo hay, del reloj
        _container.anchoredPosition = new Vector2(0f, HUD.RelojVisible ? -184f : -108f);
    }

    private const float Alto = 36f;

    private void TryBuild()
    {
        if (canvas == null)
            canvas = GetComponentInParent<Canvas>() ?? FindFirstObjectByType<Canvas>();

        if (canvas == null) return;

        GameObject go = new GameObject("Avisos", typeof(RectTransform));
        _container = go.GetComponent<RectTransform>();
        _container.SetParent(canvas.transform, false);
        _container.anchorMin = _container.anchorMax = new Vector2(0.5f, 1f);
        _container.pivot = new Vector2(0.5f, 1f);
        _container.anchoredPosition = new Vector2(0f, -108f);
        _container.sizeDelta = new Vector2(700f, 200f);

        _built = true;
    }

    // ---------- Uso desde cualquier script ----------

    public static void Show(string message)
    {
        if (string.IsNullOrEmpty(message)) return;

        if (Instance == null)
        {
            Debug.Log("[Aviso] " + message);   // sin HUD (por ejemplo en el editor sin Canvas)
            return;
        }

        Instance.Add(message);
    }

    private void Add(string message)
    {
        if (!_built) TryBuild();
        if (!_built) return;

        var arriba = new Vector2(0.5f, 1f);
        float y = -_messages.Count * Alto;
        var rt = EstiloHud.Nodo("Aviso", _container, arriba, new Vector2(0f, y), new Vector2(760f, 32f));
        var grupo = rt.gameObject.AddComponent<CanvasGroup>();
        grupo.alpha = 0f;
        EstiloHud.Caja("Fondo", rt, arriba, Vector2.zero, new Vector2(760f, 32f), EstiloHud.Alfa(EstiloHud.Fondo, 0.85f), EstiloHud.Franja);
        var text = EstiloHud.Rotulo("Texto", rt, arriba, Vector2.zero, new Vector2(760f, 32f), 19, TextAnchor.MiddleCenter, EstiloHud.Texto, false);
        text.text = message;

        _messages.Add(new Message { text = text, grupo = grupo, y = y, bornTime = Time.time });

        // Si hay demasiados, quitamos el mas viejo
        while (_messages.Count > maxMessages)
        {
            Destroy(_messages[0].grupo.gameObject);
            _messages.RemoveAt(0);
        }
    }
}
