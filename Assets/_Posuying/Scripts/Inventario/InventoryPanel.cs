using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// La ventana del inventario (TAB): mochila y cinturon a la izquierda, y a la
// derecha la ficha del objeto elegido con lo que se puede hacer con el.
//
//   Raton  arrastrar mueve (el boton derecho, la mitad); fuera de la ventana, lo suelta.
//          Doble clic o clic derecho usa o empuna; Mayus + clic pasa entre mochila y cinturon.
//   Teclas 1 a 4 lo llevan a ese hueco del cinturon; usar y soltar, las de siempre.
//   Mando  cruceta o stick para moverse; Sur coge y deja, Oeste usa, Norte suelta, Este cierra.
//   Dedos  arrastrar, o tocar y usar los botones de la ficha.
//
// Aqui no se cambia nada: se le pide al servidor (Inventory) y se dibuja lo que
// el diga. Asi la ventana no puede ensenar algo que no es verdad.
public class InventoryPanel : MonoBehaviour
{
    [Header("Referencias")]
    public Inventory inventory;              // se busca solo (jugador local)

    // Medidas a 1080p. Constantes: la escena guarda las del panel antiguo
    private const int columns = 6;
    private const float slotSize = 84f, spacing = 8f, padding = 28f, AnchoFicha = 340f, Separacion = 32f;

    private static readonly Color ColorHueco = new Color(0.075f, 0.08f, 0.095f, 1f);
    private static readonly Color ColorEncima = new Color(0.14f, 0.145f, 0.165f, 1f);
    private static readonly Color ColorVale = new Color(0.16f, 0.25f, 0.18f, 1f);

    private class Hueco
    {
        public RectTransform rt;
        public Image fondo, borde, icono, tipo;
        public Text cuenta;
        public float t;
    }

    private Canvas _canvas;
    private CanvasGroup _grupo;
    private RectTransform _raiz;
    private Hueco[] _huecos;
    private Text _ocupacion, _nombre, _clase, _descripcion, _cantidad, _ayuda;
    private Image _iconoGrande;
    private RectTransform _fantasma;
    private Image _fantasmaIcono;
    private Text _fantasmaCuenta;
    private Button _usar, _dividir, _traspasar, _soltarUno, _soltarTodo;

    private bool _abierto;
    private int _foco = -1, _encima = -1;    // hueco elegido (el de la ficha) y bajo el raton
    private int _origen = -1;                // de donde se esta llevando algo
    private int _origenItem = -1, _llevo;    // que y cuantos
    private bool _conMando, _dejado;
    private float _siguientePaso;
    private static int _cerradoEn = -1;

    /// <summary>Escape es para cerrar el inventario, no para abrir el menu (tambien el frame en que se cierra).</summary>
    public static bool CapturaEscape => UIState.InventoryOpen || _cerradoEn == Time.frameCount;

    void Update()
    {
        // Al cambiar de anfitrion (o salir y volver a entrar) tu personaje es OTRO objeto:
        // hay que engancharse al nuevo o el inventario se veria vacio y no responderia.
        Inventory actual = NetworkPlayer.LocalInventory;
        if (actual != inventory)
        {
            if (!ReferenceEquals(inventory, null)) inventory.OnInventoryChanged -= Refrescar;
            inventory = actual;
            if (inventory != null) inventory.OnInventoryChanged += Refrescar;
            Abrir(false);
        }
        if (inventory == null) return;

        if (_abierto && !SePuedeAbrir()) Abrir(false);

        if (_abierto && (Input.GetKeyDown(KeyCode.Escape) || Controles.BotonPulsado(BotonMando.Start) ||
                         ControlesTactiles.PausaPulsada || (_origen < 0 && Controles.BotonPulsado(BotonMando.Este))))
            Abrir(false);
        else if (Controles.Pulsado(Accion.Inventario) && (_abierto || SePuedeAbrir()))
            Abrir(!_abierto);

        if (_abierto) { Teclas(); Animar(); }
    }

    void OnDestroy()
    {
        if (!ReferenceEquals(inventory, null)) inventory.OnInventoryChanged -= Refrescar;
        if (_abierto) UIState.InventoryOpen = false;
        if (_canvas != null) Destroy(_canvas.gameObject);
    }

    // Ni en la sala, ni caido, ni con la partida acabada, ni con otra ventana delante
    private bool SePuedeAbrir()
    {
        if (!SalaEspera.EnJuego || UIState.ChatOpen || UIState.NetMenuOpen || UIState.SalaAbierta || ModoArcade.SinMapa) return false;
        if (MatchManager.Instance != null && MatchManager.Instance.MatchOver) return false;
        var estado = inventory.GetComponent<PlayerDownedState>();
        return inventory.SlotCount > 0 && (estado == null || estado.CanAct);
    }

    private void Abrir(bool abrir)
    {
        if (abrir == _abierto) return;
        if (abrir && _canvas == null) Construir();

        Cancelar();
        _soltandoHueco = -1;
        _abierto = abrir;
        UIState.InventoryOpen = abrir;
        _canvas.gameObject.SetActive(abrir);
        _encima = -1;
        if (!abrir) { _cerradoEn = Time.frameCount; return; }

        _grupo.alpha = 0f;
        _foco = inventory.SelectedIndex;
        if (inventory.GetSlot(_foco).IsEmpty)
            for (int i = 0; i < inventory.SlotCount; i++)
                if (!inventory.GetSlot(i).IsEmpty) { _foco = i; break; }
        Refrescar();
    }

    // ---------- Acciones ----------

    private bool Vacio(int i) => i < 0 || inventory.GetSlot(i).IsEmpty;

    // Lo natural con cada cosa: el botiquin se usa y el arma se empuna
    private void AccionPrincipal(int i)
    {
        ItemData item = inventory.GetItemAt(i);
        if (item == null) return;
        if (item.type == ItemType.Consumable) inventory.Usar(i);
        else if (item.type == ItemType.Weapon)
        {
            if (inventory.IsHotbarSlot(i)) inventory.SelectSlot(i);
            else
            {
                inventory.Mover(i, inventory.SelectedIndex, inventory.GetSlot(i).count);
                _foco = inventory.SelectedIndex;   // la seleccion se va con el arma
            }
        }
        else inventory.Traspasar(i);
        Clic();
    }

    private void Dividir(int i)
    {
        int n = inventory.GetSlot(i).count;
        if (n < 2) return;
        for (int k = inventory.hotbarSize; k < inventory.SlotCount; k++)
            if (inventory.GetSlot(k).IsEmpty) { inventory.Mover(i, k, n / 2); Clic(); return; }
        Notifications.Show("No hay huecos libres en la mochila");
    }

    private static void Clic() => SonidoSuelto.Sonar("Play_UI_Menu_Click", Vector3.zero);

    // ---------- Llevar algo de un hueco a otro (raton, dedo o mando) ----------

    private void Coger(int i, bool mitad)
    {
        Inventory.SlotData s = inventory.GetSlot(i);
        ItemData item = inventory.GetItemAt(i);
        if (s.IsEmpty || item == null) return;

        _origen = i;
        _origenItem = s.itemId;
        _llevo = mitad ? Mathf.Max(1, s.count / 2) : s.count;
        _foco = i;
        _fantasmaIcono.sprite = item.icon;
        _fantasmaIcono.enabled = item.icon != null;
        _fantasmaCuenta.text = _llevo > 1 ? _llevo.ToString() : "";
        _fantasma.gameObject.SetActive(true);
        Refrescar();
    }

    private void Dejar(int destino)
    {
        if (_origen < 0) return;
        if (destino != _origen)
        {
            inventory.Mover(_origen, destino, _llevo);
            _foco = destino;
            Clic();
        }
        Cancelar();
    }

    private void Cancelar()
    {
        _origen = _origenItem = -1;
        _llevo = 0;
        if (_fantasma != null) _fantasma.gameObject.SetActive(false);
        if (_abierto) Refrescar();
    }

    public void AlEntrar(int i) { _encima = i; _conMando = false; if (_origen < 0 && !Vacio(i)) { _foco = i; Refrescar(); } }
    public void AlSalir(int i) { if (_encima == i) _encima = -1; }

    public void AlPulsar(int i, PointerEventData e)
    {
        if (_origen >= 0) { Dejar(i); return; }     // cogido con el mando y dejado con el raton
        if (Vacio(i)) return;
        _foco = i;
        bool mayus = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        if (e.button == PointerEventData.InputButton.Left && mayus) { inventory.Traspasar(i); Clic(); }
        else if (e.button == PointerEventData.InputButton.Right || (e.button == PointerEventData.InputButton.Left && e.clickCount == 2))
            AccionPrincipal(i);
        Refrescar();
    }

    public void AlEmpezarArrastre(int i, PointerEventData e)
    {
        _dejado = false;
        _conMando = false;
        Coger(i, e.button == PointerEventData.InputButton.Right);
        AlArrastrar(e);
    }

    public void AlArrastrar(PointerEventData e)
    {
        if (_origen >= 0) _fantasma.position = e.position;
    }

    public void AlDejarEn(int i) { _dejado = true; Dejar(i); }

    public void AlAcabarArrastre(PointerEventData e)
    {
        // Fuera de la ventana: al suelo. Entre dos huecos: no pasa nada, vuelve a su sitio
        if (!_dejado && _origen >= 0 && !RectTransformUtility.RectangleContainsScreenPoint(_raiz, e.position))
            inventory.Soltar(_origen, _llevo);
        Cancelar();
    }

    // ---------- Teclado y mando ----------

    private void Teclas()
    {
        for (int k = 0; k < inventory.hotbarSize; k++)
            if (Input.GetKeyDown(KeyCode.Alpha1 + k) && _origen < 0 && !Vacio(_foco))
            {
                inventory.Mover(_foco, k, inventory.GetSlot(_foco).count);
                _foco = k;
                Clic();
            }

        // Con el mando, estos botones significan otra cosa dentro de la ventana
        if (_origen < 0 && !Vacio(_foco))
        {
            if (TeclaDe(Accion.Usar) || Controles.BotonPulsado(BotonMando.Oeste)) AccionPrincipal(_foco);
            else if (TeclaDe(Accion.Soltar) || Controles.BotonPulsado(BotonMando.Norte)) inventory.Soltar(_foco, 1);
            else if (Controles.BotonPulsado(BotonMando.L1)) Dividir(_foco);
            else if (Controles.BotonPulsado(BotonMando.R1)) { inventory.Traspasar(_foco); Clic(); }
        }

        if (!Controles.MandoConectado) return;
        MantenerSoltar();
        if (Controles.BotonPulsado(BotonMando.R3)) inventory.Ordenar();
        if (_origen >= 0 && Controles.BotonPulsado(BotonMando.Este)) { Cancelar(); return; }
        if (Controles.BotonPulsado(BotonMando.Sur))
        {
            _conMando = true;       // lo cogido se dibuja en su hueco, no donde este el raton
            if (_origen >= 0) Dejar(_foco); else Coger(_foco, false);
        }

        Vector2Int paso = Paso();
        if (paso == Vector2Int.zero) return;
        _conMando = true;
        _foco = Vecino(_foco, paso);
        Refrescar();
    }

    // Mantener el boton de soltar tira lo que quede del monton
    private const float MantenerParaTodo = 0.45f;
    private float _soltandoDesde;
    private int _soltandoHueco = -1, _soltandoItem;

    private void MantenerSoltar()
    {
        if (Controles.BotonPulsado(BotonMando.Norte) && _origen < 0 && !Vacio(_foco))
        {
            _soltandoDesde = Time.unscaledTime;
            _soltandoHueco = _foco;
            _soltandoItem = inventory.GetSlot(_foco).itemId;
            return;
        }
        if (_soltandoHueco < 0) return;
        Inventory.SlotData s = inventory.GetSlot(_soltandoHueco);
        bool sigue = Controles.BotonMantenido(BotonMando.Norte) && _origen < 0 && _foco == _soltandoHueco &&
                     !s.IsEmpty && s.itemId == _soltandoItem;
        if (sigue && Time.unscaledTime - _soltandoDesde < MantenerParaTodo) return;
        if (sigue) inventory.Soltar(_soltandoHueco, s.count);
        _soltandoHueco = -1;
    }

    private static bool TeclaDe(Accion a) => Controles.Tecla(a) != KeyCode.None && Input.GetKeyDown(Controles.Tecla(a));

    private Vector2Int Paso()
    {
        if (Controles.BotonPulsado(BotonMando.Izquierda)) return Vector2Int.left;
        if (Controles.BotonPulsado(BotonMando.Derecha)) return Vector2Int.right;
        if (Controles.BotonPulsado(BotonMando.Arriba)) return Vector2Int.up;
        if (Controles.BotonPulsado(BotonMando.Abajo)) return Vector2Int.down;

        Vector2 v = UnityEngine.InputSystem.Gamepad.current != null
            ? UnityEngine.InputSystem.Gamepad.current.leftStick.ReadValue() : Vector2.zero;
        if (v.magnitude < 0.5f) { _siguientePaso = 0f; return Vector2Int.zero; }
        if (Time.unscaledTime < _siguientePaso) return Vector2Int.zero;
        _siguientePaso = Time.unscaledTime + (_siguientePaso <= 0f ? 0.35f : 0.13f);
        return Mathf.Abs(v.x) > Mathf.Abs(v.y) ? new Vector2Int((int)Mathf.Sign(v.x), 0) : new Vector2Int(0, (int)Mathf.Sign(v.y));
    }

    // El hueco mas cercano en esa direccion, mirando donde estan dibujados
    private int Vecino(int desde, Vector2Int dir)
    {
        if (desde < 0) return 0;
        Vector2 p = _huecos[desde].rt.anchoredPosition;
        int mejor = desde;
        float menor = float.MaxValue;
        for (int i = 0; i < _huecos.Length; i++)
        {
            Vector2 d = _huecos[i].rt.anchoredPosition - p;
            float avance = d.x * dir.x + d.y * dir.y, lado = Mathf.Abs(d.x * dir.y) + Mathf.Abs(d.y * dir.x);
            if (i == desde || avance < 1f || (dir.y == 0 && lado > slotSize * 0.5f)) continue;
            float coste = avance + lado * 2f;
            if (coste < menor) { menor = coste; mejor = i; }
        }
        return mejor;
    }

    // ---------- Construccion ----------

    private void Construir()
    {
        int mochila = inventory.backpackSize, cinturon = inventory.hotbarSize;
        int filas = Mathf.CeilToInt(mochila / (float)columns);
        float paso = slotSize + spacing;
        float anchoRejilla = columns * paso - spacing;
        float ancho = padding * 2f + anchoRejilla + Separacion + AnchoFicha;
        float alto = padding * 2f + 48f + filas * paso + 44f + slotSize + 46f;

        var go = new GameObject("CanvasInventario", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(CanvasGroup));
        _canvas = go.GetComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = 20;
        var escala = go.GetComponent<CanvasScaler>();
        escala.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        escala.referenceResolution = new Vector2(1920f, 1080f);
        escala.matchWidthOrHeight = 1f;
        _grupo = go.GetComponent<CanvasGroup>();

        var centro = new Vector2(0.5f, 0.5f);
        var ai = new Vector2(0f, 1f);       // arriba a la izquierda: todo se mide desde ahi
        var velo = EstiloHud.Caja("Velo", go.transform, centro, Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0.72f));
        velo.rectTransform.anchorMin = Vector2.zero;
        velo.rectTransform.anchorMax = Vector2.one;

        var panel = EstiloHud.Caja("Ventana", go.transform, centro, Vector2.zero, new Vector2(ancho, alto), new Color(0.02f, 0.025f, 0.035f, 0.97f));
        _raiz = panel.rectTransform;
        EstiloHud.Caja("Acento", _raiz, ai, Vector2.zero, new Vector2(ancho, 3f), EstiloMenu.Acento);

        float x = padding, y = -padding;
        Rotulo("Titulo", _raiz, new Vector2(x, y), new Vector2(200f, 36f), 30, TextAnchor.MiddleLeft, EstiloHud.Texto).text = "MOCHILA";
        _ocupacion = Rotulo("Ocupacion", _raiz, new Vector2(x + 130f, y - 3f), new Vector2(120f, 36f), 18, TextAnchor.MiddleLeft, EstiloHud.Suave);
        Boton("ORDENAR", _raiz, new Vector2(x + anchoRejilla - 130f, y - 1f), new Vector2(130f, 34f), 17, () => { inventory.Ordenar(); Clic(); });
        y -= 48f;

        _huecos = new Hueco[mochila + cinturon];
        for (int i = 0; i < mochila; i++)
            CrearHueco(cinturon + i, new Vector2(x + i % columns * paso, y - i / columns * paso), "");
        y -= filas * paso + 6f;

        Rotulo("Cinturon", _raiz, new Vector2(x, y), new Vector2(200f, 30f), 20, TextAnchor.MiddleLeft, EstiloHud.Suave).text = "CINTURÓN";
        y -= 38f;
        for (int i = 0; i < cinturon; i++) CrearHueco(i, new Vector2(x + i * paso, y), (i + 1).ToString());
        y -= slotSize + 14f;

        _ayuda = Rotulo("Ayuda", _raiz, new Vector2(x, y), new Vector2(ancho - padding * 2f, 28f), 16, TextAnchor.MiddleLeft, EstiloHud.Suave, false);

        // ---- Ficha ----
        float fx = padding + anchoRejilla + Separacion, fy = -padding;
        EstiloHud.Caja("Division", _raiz, ai, new Vector2(fx - Separacion * 0.5f, fy), new Vector2(1f, alto - padding * 2f - 46f), EstiloMenu.Linea);
        Boton("X", _raiz, new Vector2(fx + AnchoFicha - 34f, fy), new Vector2(34f, 34f), 18, () => Abrir(false));
        fy -= 48f;
        var marco = EstiloHud.Caja("Marco", _raiz, ai, new Vector2(fx, fy), new Vector2(AnchoFicha, 170f), ColorHueco);
        _iconoGrande = EstiloHud.Caja("Icono", marco.transform, centro, Vector2.zero, new Vector2(140f, 140f), Color.white);
        _iconoGrande.preserveAspect = true;
        _cantidad = EstiloHud.Rotulo("Cantidad", marco.transform, new Vector2(1f, 0f), new Vector2(-10f, 6f), new Vector2(120f, 30f), 24, TextAnchor.LowerRight, EstiloHud.Texto);
        fy -= 182f;
        _nombre = Rotulo("Nombre", _raiz, new Vector2(fx, fy), new Vector2(AnchoFicha, 34f), 26, TextAnchor.MiddleLeft, EstiloHud.Texto);
        fy -= 32f;
        _clase = Rotulo("Clase", _raiz, new Vector2(fx, fy), new Vector2(AnchoFicha, 24f), 16, TextAnchor.MiddleLeft, EstiloHud.Suave);
        fy -= 30f;
        _descripcion = Rotulo("Descripcion", _raiz, new Vector2(fx, fy), new Vector2(AnchoFicha, 66f), 17, TextAnchor.UpperLeft, EstiloHud.Suave, false);
        _descripcion.horizontalOverflow = HorizontalWrapMode.Wrap;
        fy -= 76f;

        var bt = new Vector2(AnchoFicha, 40f);
        var medio = new Vector2((AnchoFicha - spacing) * 0.5f, 40f);
        float dx = medio.x + spacing;
        _usar = Boton("USAR", _raiz, new Vector2(fx, fy), bt, 19, () => AccionPrincipal(_foco), true);
        fy -= 48f;
        _traspasar = Boton("", _raiz, new Vector2(fx, fy), medio, 17, () => { inventory.Traspasar(_foco); Clic(); });
        _dividir = Boton("DIVIDIR", _raiz, new Vector2(fx + dx, fy), medio, 17, () => Dividir(_foco));
        fy -= 48f;
        _soltarUno = Boton("SOLTAR 1", _raiz, new Vector2(fx, fy), medio, 17, () => inventory.Soltar(_foco, 1));
        _soltarTodo = Boton("SOLTAR TODO", _raiz, new Vector2(fx + dx, fy), medio, 17, () => inventory.Soltar(_foco, inventory.GetSlot(_foco).count));

        // ---- Lo que se lleva en la mano ----
        _fantasma = EstiloHud.Nodo("Fantasma", go.transform, centro, Vector2.zero, new Vector2(slotSize, slotSize));
        _fantasmaIcono = EstiloHud.Caja("Icono", _fantasma, centro, Vector2.zero, new Vector2(slotSize, slotSize), new Color(1f, 1f, 1f, 0.9f));
        _fantasmaIcono.preserveAspect = true;
        _fantasmaCuenta = EstiloHud.Rotulo("Cuenta", _fantasma, centro, Vector2.zero, new Vector2(slotSize - 10f, slotSize - 8f), 20, TextAnchor.LowerRight, EstiloHud.Texto);
        _fantasma.gameObject.SetActive(false);

        go.SetActive(false);
        SonidoSuelto.Preparar("Play_UI_Menu_Click");
    }

    private static Text Rotulo(string n, Transform padre, Vector2 pos, Vector2 tam, int letra, TextAnchor ancla, Color color, bool titulos = true) =>
        EstiloHud.Rotulo(n, padre, new Vector2(0f, 1f), pos, tam, letra, ancla, color, titulos);

    private static Button Boton(string texto, Transform padre, Vector2 pos, Vector2 tam, int letra, System.Action alPulsar, bool primario = false)
    {
        var fondo = EstiloHud.Caja("Boton" + texto, padre, new Vector2(0f, 1f), pos, tam, EstiloMenu.BotonFondo);
        fondo.raycastTarget = true;
        var b = fondo.gameObject.AddComponent<Button>();
        b.transition = Selectable.Transition.None;
        b.navigation = new Navigation { mode = Navigation.Mode.None };   // el mando va por su cuenta
        b.onClick.AddListener(() => alPulsar());
        var t = EstiloHud.Rotulo("Texto", fondo.transform, new Vector2(0.5f, 0.5f), Vector2.zero, tam, letra, TextAnchor.MiddleCenter, EstiloHud.Texto);
        t.text = texto;
        var vista = fondo.gameObject.AddComponent<BotonMenu>();
        vista.estilo = primario ? BotonMenu.Estilo.Primario : BotonMenu.Estilo.Normal;
        vista.fondo = fondo;
        vista.texto = t;
        return b;
    }

    private void CrearHueco(int i, Vector2 pos, string tecla)
    {
        var h = new Hueco();
        var tam = new Vector2(slotSize, slotSize);
        var centro = new Vector2(0.5f, 0.5f);
        h.borde = EstiloHud.Caja("Hueco" + i, _raiz, new Vector2(0f, 1f), pos, tam, EstiloMenu.Linea);
        h.borde.raycastTarget = true;
        h.rt = h.borde.rectTransform;
        h.fondo = EstiloHud.Caja("Fondo", h.rt, centro, Vector2.zero, tam - Vector2.one * 3f, ColorHueco);
        h.tipo = EstiloHud.Caja("Tipo", h.rt, new Vector2(0.5f, 0f), new Vector2(0f, 1.5f), new Vector2(slotSize - 3f, 3f), Color.clear);
        h.icono = EstiloHud.Caja("Icono", h.rt, centro, Vector2.zero, tam * 0.76f, Color.white);
        h.icono.preserveAspect = true;
        h.cuenta = EstiloHud.Rotulo("Cuenta", h.rt, centro, Vector2.zero, tam - new Vector2(14f, 12f), 20, TextAnchor.LowerRight, EstiloHud.Texto);
        if (tecla != "")
            EstiloHud.Rotulo("Tecla", h.rt, centro, Vector2.zero, tam - new Vector2(14f, 10f), 15, TextAnchor.UpperLeft, EstiloHud.Suave).text = tecla;

        var b = h.borde.gameObject.AddComponent<InventorySlotButton>();
        b.index = i;
        b.panel = this;
        _huecos[i] = h;
    }

    // ---------- Dibujo ----------

    private static Color ColorDe(ItemType t) =>
        t == ItemType.Weapon ? EstiloHud.Rojo : t == ItemType.Consumable ? EstiloHud.Verde : EstiloHud.Ambar;

    private void Refrescar()
    {
        if (!_abierto || _canvas == null || inventory == null) return;

        // Lo que se llevaba ya no esta donde estaba (se ha gastado, se ha movido): se suelta
        if (_origen >= 0 && inventory.GetSlot(_origen).itemId != _origenItem) { Cancelar(); return; }

        int ocupados = 0;
        for (int i = 0; i < _huecos.Length; i++)
        {
            var h = _huecos[i];
            Inventory.SlotData s = inventory.GetSlot(i);
            ItemData item = inventory.GetItemAt(i);
            bool hay = !s.IsEmpty && item != null;
            if (hay && !inventory.IsHotbarSlot(i)) ocupados++;

            int quedan = i == _origen ? s.count - _llevo : s.count;
            h.icono.enabled = hay && item.icon != null;
            if (hay) h.icono.sprite = item.icon;
            h.icono.color = new Color(1f, 1f, 1f, quedan > 0 ? 1f : 0.25f);
            h.cuenta.text = hay && quedan > 1 ? quedan.ToString() : "";
            h.tipo.color = hay ? ColorDe(item.type) : Color.clear;
        }
        _ocupacion.text = ocupados + " / " + inventory.backpackSize;
        Ficha();
        Ayuda();
    }

    private void Ficha()
    {
        ItemData item = inventory.GetItemAt(_foco);
        bool hay = item != null && !Vacio(_foco);
        int n = hay ? inventory.GetSlot(_foco).count : 0;
        bool enCinturon = inventory.IsHotbarSlot(_foco);
        bool bomba = hay && MisionBomba.Instance != null && item == MisionBomba.Instance.itemBomba;

        _iconoGrande.enabled = hay && item.icon != null;
        if (hay) _iconoGrande.sprite = item.icon;
        _cantidad.text = hay && item.maxStack > 1 ? n + " / " + item.maxStack : "";
        _nombre.text = hay ? item.itemName : "";
        _clase.text = !hay ? "" : item.type == ItemType.Weapon ? "ARMA" : item.type == ItemType.Consumable ? "CURACIÓN" : "OBJETO CLAVE";
        if (hay) _clase.color = ColorDe(item.type);
        _descripcion.text = hay ? item.descripcion : "Elige un objeto para ver qué es y qué puedes hacer con él.";

        bool empunada = hay && item.type == ItemType.Weapon && _foco == inventory.SelectedIndex;
        Poner(_usar, hay && item.type != ItemType.Generic, hay && item.type == ItemType.Weapon ? (empunada ? "EN LA MANO" : "EMPUÑAR") : "USAR", !empunada);
        Poner(_traspasar, hay, enCinturon ? "A LA MOCHILA" : "AL CINTURÓN", true);
        Poner(_dividir, hay && item.maxStack > 1, "DIVIDIR", n > 1);
        Poner(_soltarUno, hay, n > 1 ? "SOLTAR 1" : "SOLTAR", true);
        Poner(_soltarTodo, hay && n > 1 && !bomba, "SOLTAR TODO", true);
    }

    private static void Poner(Button b, bool ver, string texto, bool activo)
    {
        if (b.gameObject.activeSelf != ver) b.gameObject.SetActive(ver);
        b.interactable = activo;
        b.GetComponentInChildren<Text>(true).text = texto;
    }

    private void Ayuda()
    {
        if (ControlesTactiles.Activos)
            _ayuda.text = "Arrastra para mover   ·   Fuera de la ventana, al suelo";
        else if (Controles.UsandoMando)
            _ayuda.text = (_origen >= 0 ? Controles.NombreBoton(BotonMando.Sur) + ": dejar   ·   " + Controles.NombreBoton(BotonMando.Este) + ": cancelar"
                : Controles.NombreBoton(BotonMando.Sur) + ": coger   ·   " + Controles.NombreBoton(BotonMando.Oeste) + ": usar   ·   " +
                  Controles.NombreBoton(BotonMando.Norte) + ": soltar (mantener: todo)   ·   " +
                  Controles.NombreBoton(BotonMando.L1) + ": dividir   ·   " + Controles.NombreBoton(BotonMando.R1) + ": cambiar de sitio   ·   " +
                  Controles.NombreBoton(BotonMando.R3) + ": ordenar   ·   " +
                  Controles.NombreBoton(BotonMando.Este) + ": cerrar");
        else
            _ayuda.text = "Arrastra para mover (botón derecho: la mitad)   ·   Doble clic: usar   ·   Mayús + clic: cambiar de sitio   ·   " +
                          Controles.NombreTecla(Controles.Tecla(Accion.Soltar)) + ": soltar";
    }

    private void Animar()
    {
        float dt = Time.unscaledDeltaTime;
        _grupo.alpha = Mathf.MoveTowards(_grupo.alpha, 1f, dt * 8f);
        float k = EstiloMenu.Frenada(_grupo.alpha);
        _raiz.localScale = Vector3.one * Mathf.Lerp(0.97f, 1f, k);

        int destino = _origen < 0 ? -1 : _conMando ? _foco : _encima;
        for (int i = 0; i < _huecos.Length; i++)
        {
            var h = _huecos[i];
            h.t = Mathf.MoveTowards(h.t, i == _encima || i == destino ? 1f : 0f, dt * 10f);
            h.fondo.color = Color.Lerp(ColorHueco, i == destino && i != _origen ? ColorVale : ColorEncima, h.t);
            h.borde.color = i == _foco ? EstiloHud.Hueso
                : i == inventory.SelectedIndex ? EstiloHud.Rojo : EstiloMenu.Linea;   // rojo: el que llevas en la mano
        }
        if (_origen >= 0 && _conMando) _fantasma.position = _huecos[_foco].rt.TransformPoint(_huecos[_foco].rt.rect.center) + Vector3.up * 14f;
    }
}
