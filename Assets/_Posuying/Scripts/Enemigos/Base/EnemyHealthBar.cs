using UnityEngine;
using UnityEngine.UI;

public class EnemyHealthBar : MonoBehaviour
{
    public EnemyBehaviour enemy;
    public Image fillBar;
    public Image background;
    public float maxHealth = 1000f;

    private const float Largo = 0.55f, Grosor = 0.3f;

    // Mas oscuro que el rojo del HUD: la bruma lo aclara y se veia rosa
    private static readonly Color RojoVida = new Color(0.62f, 0.04f, 0.04f, 1f);

    private float _fullWidth;

    // De cerca encoge: con varios encima, barras y nombres tapaban media pantalla
    private const float EncogeDesde = 4f, EncogeHasta = 0.3f;
    private Vector3 _escala;
    private float _cerca = 1f;

    void Awake() => _escala = transform.localScale;

    // Camara a la que miran TODAS las barras. Es compartida porque siempre es la
    // misma, y asi se resuelve una vez por frame en vez de una por enemigo.
    private static Camera _shared;
    private static int _resolvedFrame = -1;

    // OJO: LateUpdate, no Update.
    //
    // La barra es HIJA del enemigo, asi que hereda su rotacion. Unity ejecuta
    // primero todos los Update() y DESPUES mueve y rota a los personajes (la
    // navegacion y el CharacterController). Si orientaramos la barra en Update,
    // el movimiento posterior del padre desharia esa orientacion en el mismo
    // frame: unos pocos grados en los enemigos que giran suave (no se nota) y
    // un bandazo entero en el saltarin, que se mueve a saltos.
    //
    // LateUpdate corre cuando ya se ha movido todo, asi que la orientacion es
    // la ultima palabra y no depende del orden de ejecucion de los scripts.
    void LateUpdate()
    {
        if (enemy == null || !enemy.gameObject.activeSelf) return;

        // Cadaver: la barra sobra (el cuerpo se queda un rato en el suelo)
        if (enemy.IsDead)
        {
            if (fillBar != null) fillBar.enabled = false;
            if (background != null) background.enabled = false;
            if (_nombre != null) _nombre.enabled = false;
            return;
        }

        Transform cam = ActiveCamera();
        if (cam == null) return;

        // Se deshace en la bruma con el enemigo: la barra no puede delatar a uno que no se ve
        float nitidez = Bruma.Nitidez(transform.position, cam.position);
        bool tapada = nitidez < 0.02f;
        if (fillBar != null) fillBar.enabled = !tapada;
        if (background != null) background.enabled = !tapada;
        _cerca = Mathf.Clamp(Vector3.Distance(transform.position, cam.position) / EncogeDesde, EncogeHasta, 1f);
        transform.localScale = _escala * _cerca;
        PonerNombre(tapada ? 0f : nitidez);
        if (tapada) return;

        FaceCamera(cam);

        if (background != null) background.color = Aclarar(EstiloHud.FondoBarra, nitidez);
        if (fillBar == null) return;

        EnsureFullWidth();

        // La vida maxima la manda el servidor (el director de hordas la fija al crear el enemigo)
        maxHealth = enemy.GetMaxHealth();
        float ratio = maxHealth > 0f ? Mathf.Clamp01(enemy.GetHealth() / maxHealth) : 0f;

        Vector2 size = fillBar.rectTransform.sizeDelta;
        size.x = _fullWidth * ratio;
        fillBar.rectTransform.sizeDelta = size;
        fillBar.color = Aclarar(RojoVida, nitidez);

        // Centrar va DESPUES de cambiar la anchura, y cada frame en vez de una
        // sola vez al arrancar: hacerlo en Start dependia de cuando se activaba
        // cada enemigo, y por eso unos salian centrados y otros ladeados.
        Center(background);
        Center(fillBar.rectTransform);
    }

    // ---------- Nombre (chat de Twitch) ----------
    // Va en el mismo lienzo que la barra: gira con ella y las paredes lo tapan.

    private Text _nombre;
    private string _nombreVisto = "";

    private void PonerNombre(float nitidez)
    {
        string nombre = enemy.Nombre;
        if (nombre.Length == 0 && _nombre == null) return;   // casi todos
        if (_nombre == null) CrearNombre();
        if (_nombreVisto != nombre) _nombre.text = _nombreVisto = nombre;
        _nombre.enabled = nombre.Length > 0 && nitidez > 0f;
        _nombre.color = Aclarar(ColorNombre, nitidez);
    }

    private void CrearNombre()
    {
        Transform lienzo = background != null ? background.transform.parent : fillBar.transform.parent;
        _nombre = new GameObject("Nombre", typeof(RectTransform)).AddComponent<Text>();
        var rt = _nombre.rectTransform;
        rt.SetParent(lienzo, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0f);
        _nombre.font = EstiloMenu.Titulos;
        _nombre.fontSize = 48;
        _nombre.alignment = TextAnchor.LowerCenter;
        _nombre.horizontalOverflow = HorizontalWrapMode.Overflow;
        _nombre.verticalOverflow = VerticalWrapMode.Overflow;
        _nombre.supportRichText = false;
        _nombre.raycastTarget = false;
        rt.sizeDelta = new Vector2(10f, 60f);
        // La letra, siempre del mismo tamano en metros, tenga la escala que tenga el lienzo
        float escala = Mathf.Max(0.00001f, lienzo.lossyScale.y / _cerca);
        rt.localScale = Vector3.one * (AltoLetra / 48f / escala);
        rt.anchoredPosition = new Vector2(0f, 0.07f / escala);
    }

    private const float AltoLetra = 0.17f;   // metros
    private static readonly Color ColorNombre = new Color(0.86f, 0.78f, 1f);   // el morado de Twitch, mas claro para leerse en la bruma

    // A donde tiene que mirar la barra.
    //
    // OJO: antes esto se guardaba UNA VEZ y no se volvia a mirar. El problema es
    // que al principio la camara activa es la del menu, y MenuCamera la APAGA en
    // cuanto aparece tu jugador... pero sin destruirla. Los enemigos que ya
    // existian se quedaban mirando a esa camara apagada para siempre (su
    // Transform sigue vivo, asi que nunca volvia a ser null) y su barra dejaba
    // de seguirte, mientras que los que aparecian despues si funcionaban.
    //
    // Ahora se comprueba que siga siendo valida y, si no, se busca otra.
    private static Transform ActiveCamera()
    {
        if (_resolvedFrame == Time.frameCount)
            return _shared != null ? _shared.transform : null;

        _resolvedFrame = Time.frameCount;

        if (IsUsable(_shared)) return _shared.transform;

        // La del jugador local es la buena; Camera.main solo como respaldo
        var local = NetworkPlayer.LocalPlayer;
        if (local != null)
        {
            Camera own = local.GetComponentInChildren<Camera>(true);
            if (IsUsable(own))
            {
                _shared = own;
                return own.transform;
            }
        }

        _shared = Camera.main;
        return _shared != null ? _shared.transform : null;
    }

    // Orienta la barra hacia la camara, pero SOLO girando sobre el eje Y.
    //
    // Antes se usaba LookAt, que apunta a la POSICION de la camara, altura
    // incluida. Con un enemigo a tu misma altura apenas se nota, pero con uno
    // que salta muy por encima de ti la barra tiene que inclinarse para
    // "mirarte": se escorza y se ve como una linea torcida. Ese era el caso del
    // saltarin, el unico enemigo que se eleva de verdad.
    //
    // Anulando la componente vertical, la barra siempre queda horizontal y
    // legible, este el enemigo por los aires o en un piso de arriba.
    private void FaceCamera(Transform cam)
    {
        // Del observador hacia la barra: asi la cara visible del Canvas queda
        // mirando a la camara y no hace falta el giro de 180 grados de antes.
        Vector3 away = transform.position - cam.position;
        away.y = 0f;

        // Justo encima o debajo de la camara no hay direccion horizontal valida
        if (away.sqrMagnitude < 0.0001f) return;

        transform.rotation = Quaternion.LookRotation(away, Vector3.up);
    }

    private static bool IsUsable(Camera cam)
    {
        return cam != null && cam.enabled && cam.gameObject.activeInHierarchy;
    }

    private static Color Aclarar(Color color, float cuanto)
    {
        color.a *= cuanto;
        return color;
    }

    private void EnsureFullWidth()
    {
        if (_fullWidth > 0f) return;

        // Del fondo mejor que del relleno: el fondo nunca encoge, asi que su
        // anchura es siempre la de la barra completa.
        RectTransform reference = background != null
            ? background.rectTransform
            : fillBar.rectTransform;

        // Mas corta y fina que la del prefab: de cerca tapaba media pantalla
        _fullWidth = reference.rect.width * Largo;
        float alto = reference.rect.height * Grosor;
        if (background != null) Medir(background.rectTransform, alto);
        Medir(fillBar.rectTransform, alto);
    }

    private void Medir(RectTransform rt, float alto)
    {
        rt.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, _fullWidth);
        rt.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, alto);
    }

    private void Center(Image image)
    {
        if (image != null) Center(image.rectTransform);
    }

    // Deja la barra centrada sobre el eje del enemigo.
    //
    // El pivote esta en el borde izquierdo (hace falta para que la vida se vacie
    // hacia la izquierda al encoger la anchura), pero anclado al centro con
    // posicion 0 ese borde cae sobre el eje y la barra entera queda a la derecha.
    //
    // Lo que se fija es el BORDE IZQUIERDO, en -mitad de la anchura completa.
    // Asi el relleno mengua sin moverse y el conjunto queda centrado. La formula
    // vale para cualquier pivote, no solo para el 0.
    private void Center(RectTransform rt)
    {
        if (rt == null || _fullWidth <= 0f) return;

        Vector2 position = rt.anchoredPosition;
        position.x = -_fullWidth * 0.5f + rt.pivot.x * rt.rect.width;
        rt.anchoredPosition = position;
    }
}
