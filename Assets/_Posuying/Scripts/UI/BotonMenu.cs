using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Aspecto animado de los botones del menu: al pasar por encima (o elegirlo con el
// mando) cambia de color con suavidad, aparece la linea de acento y, en la
// navegacion, el texto se desplaza un poco. Sustituye al tintado de Unity, que
// cambia de golpe y delata un menu "de prueba".
public class BotonMenu : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
    ISelectHandler, IDeselectHandler, IPointerDownHandler, IPointerUpHandler
{
    public enum Estilo { Navegacion, Normal, Primario, Peligro }

    public Estilo estilo = Estilo.Normal;
    public Text texto;
    public Image fondo;
    public RectTransform linea;        // barra de acento (izquierda en navegacion, abajo en el resto)
    public RectTransform desplazable;  // lo que se mueve al pasar por encima (navegacion)

    /// <summary>Marcado como elegido (la pestana abierta): se queda iluminado.</summary>
    public bool Marcado { get; set; }

    private Button _boton;
    private bool _encima, _elegido, _pulsado;
    private float _t;          // 0 = reposo, 1 = iluminado
    private float _tPulsado;
    private Vector2 _posInicial;
    private bool _iniciado;
    private Color _colorBase = new Color(-1f, 0f, 0f);   // color propio (botones de color, como las muestras)

    // En el primer Update y no en Awake: el menu rellena los campos justo despues de AddComponent
    private void Iniciar()
    {
        _iniciado = true;
        _boton = GetComponent<Button>();
        if (desplazable != null) _posInicial = desplazable.anchoredPosition;
    }

    /// <summary>Para botones cuyo fondo es un dato (p. ej. el color del uniforme o "listo").</summary>
    public void FijarColorBase(Color c) { _colorBase = c; }
    public void QuitarColorBase() { _colorBase = new Color(-1f, 0f, 0f); }

    public void OnPointerEnter(PointerEventData e) { _encima = true; }
    public void OnPointerExit(PointerEventData e) { _encima = false; _pulsado = false; }
    public void OnSelect(BaseEventData e) { _elegido = true; }
    public void OnDeselect(BaseEventData e) { _elegido = false; }
    public void OnPointerDown(PointerEventData e) { _pulsado = true; }
    public void OnPointerUp(PointerEventData e) { _pulsado = false; }

    void OnDisable() { _encima = _elegido = _pulsado = false; }

    void Update()
    {
        if (!_iniciado) Iniciar();
        bool activo = _boton == null || _boton.interactable;
        float objetivo = activo && (_encima || _elegido || Marcado) ? 1f : 0f;
        float dt = Time.unscaledDeltaTime;
        _t = Mathf.MoveTowards(_t, objetivo, dt * (objetivo > _t ? 9f : 6f));
        _tPulsado = Mathf.MoveTowards(_tPulsado, _pulsado ? 1f : 0f, dt * 14f);
        float k = EstiloMenu.Frenada(_t);

        switch (estilo)
        {
            case Estilo.Navegacion:
                if (texto != null) texto.color = Color.Lerp(activo ? EstiloMenu.TextoSuave : EstiloMenu.TextoTenue, EstiloMenu.Texto, k);
                if (linea != null) linea.localScale = new Vector3(1f, Mathf.Lerp(0f, 1f, k), 1f);
                if (desplazable != null) desplazable.anchoredPosition = _posInicial + new Vector2(Mathf.Lerp(0f, 12f, k), 0f);
                break;

            case Estilo.Normal:
                if (fondo != null)
                    fondo.color = _colorBase.r >= 0f
                        ? Color.Lerp(_colorBase, Color.white, k * 0.25f)
                        : Color.Lerp(EstiloMenu.BotonFondo, EstiloMenu.BotonFondoEncima, k);
                if (texto != null) texto.color = Color.Lerp(activo ? EstiloMenu.TextoSuave : EstiloMenu.TextoTenue, EstiloMenu.Texto, activo ? 0.55f + 0.45f * k : 0f);
                if (linea != null) linea.localScale = new Vector3(Mathf.Lerp(0f, 1f, k), 1f, 1f);
                break;

            case Estilo.Peligro:   // salir, abandonar: texto rojizo, sin fondo llamativo
                if (fondo != null) fondo.color = Color.Lerp(EstiloMenu.BotonFondo, EstiloMenu.PeligroEncima, k);
                if (texto != null) texto.color = Color.Lerp(EstiloMenu.AcentoTexto * new Color(1f, 1f, 1f, 0.8f), EstiloMenu.Texto, k);
                if (linea != null) linea.localScale = new Vector3(Mathf.Lerp(0f, 1f, k), 1f, 1f);
                break;

            case Estilo.Primario:
                if (fondo != null)
                {
                    Color propio = _colorBase.r >= 0f ? _colorBase : EstiloMenu.Acento;
                    Color reposo = activo ? propio : new Color(0.25f, 0.25f, 0.27f, 0.6f);
                    Color encima = _colorBase.r >= 0f ? Color.Lerp(propio, Color.white, 0.18f) : EstiloMenu.AcentoVivo;
                    fondo.color = Color.Lerp(reposo, activo ? encima : reposo, k);
                }
                if (texto != null) texto.color = activo ? EstiloMenu.Texto : EstiloMenu.TextoTenue;
                break;
        }

        // Al pulsar se hunde un poco
        float escala = 1f - 0.03f * _tPulsado;
        transform.localScale = new Vector3(escala, escala, 1f);
    }
}
