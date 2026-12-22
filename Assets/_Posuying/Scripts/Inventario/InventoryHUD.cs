using UnityEngine;
using UnityEngine.UI;

// Dibuja la hotbar automaticamente bajo un contenedor UI.
// Solo hay que asignar el Inventory y un objeto UI vacio (container).
public class InventoryHUD : MonoBehaviour
{
    public Inventory inventory;
    public RectTransform container;   // objeto UI vacio dentro del Canvas

    [Header("Estilo")]
    public float slotSize = 64f;
    public float spacing = 6f;

    private Image[] _bgs;
    private Image[] _icons;
    private Text[] _counts, _teclas;
    private Image[] _lineas;
    private float[] _t;               // 0 = en reposo, 1 = elegido
    private Text _nombre;             // el objeto elegido, un par de segundos tras cambiar
    private CanvasGroup _grupo;
    private float _cambioEn = -99f;
    private int _elegidoVisto = -1;
    private string _nombreVisto = "";

    private bool _built = false;

    void Update()
    {
        if (_built)
        {
            // El cinturon no pinta nada en la sala de espera (taparia los botones)
            bool ver = SalaEspera.EnJuego && !UIState.NetMenuOpen && !ModoArcade.SinMapa &&
                       !(MatchManager.Instance != null && MatchManager.Instance.MatchOver);
            if (ver) Animar();
            if (container.gameObject.activeSelf != ver) container.gameObject.SetActive(ver);

            // Mismo motivo que en InventoryPanel: tras un cambio de anfitrion el
            // personaje es otro objeto y hay que engancharse al nuevo.
            Inventory actual = NetworkPlayer.LocalInventory;
            if (actual != null && actual != inventory)
            {
                if (inventory != null) inventory.OnInventoryChanged -= Refresh;
                inventory = actual;
                inventory.OnInventoryChanged += Refresh;
                Refresh();
            }
            return;
        }

        // En red el inventario llega con el jugador local, que aparece al conectar
        if (inventory == null)
            inventory = NetworkPlayer.LocalInventory;

        if (inventory == null || container == null) return;

        BuildSlots();
        inventory.OnInventoryChanged += Refresh;
        Refresh();
        _built = true;
    }

    void OnDestroy()
    {
        if (inventory != null)
            inventory.OnInventoryChanged -= Refresh;
    }

    // El panel del inventario decide que hacer: coger, soltar, apilar o cambiar
    private void OnHotbarSlotClicked(int index)
    {
        if (_panel == null)
            _panel = FindFirstObjectByType<InventoryPanel>();

        if (_panel != null)
            _panel.HandleSlotClick(index);
    }

    private InventoryPanel _panel;

    void BuildSlots()
    {
        int n = inventory.hotbarSize;   // abajo solo se ve el cinturon
        _bgs = new Image[n];
        _icons = new Image[n];
        _counts = new Text[n];

        _teclas = new Text[n];
        _lineas = new Image[n];
        _t = new float[n];
        _grupo = container.gameObject.GetComponent<CanvasGroup>();
        if (_grupo == null) _grupo = container.gameObject.AddComponent<CanvasGroup>();
        _nombre = EstiloHud.Rotulo("Nombre", container, new Vector2(0.5f, 0.5f), new Vector2(0f, slotSize * 0.5f + 20f),
                                   new Vector2(400f, 24f), 17, TextAnchor.MiddleCenter, EstiloHud.Texto);

        float totalWidth = n * slotSize + (n - 1) * spacing;
        float startX = -totalWidth / 2f + slotSize / 2f;

        for (int i = 0; i < n; i++)
        {
            // Fondo del slot
            GameObject slotGO = new GameObject("Slot" + i, typeof(RectTransform), typeof(Image));
            RectTransform rt = slotGO.GetComponent<RectTransform>();
            rt.SetParent(container, false);
            rt.sizeDelta = new Vector2(slotSize, slotSize);
            rt.anchoredPosition = new Vector2(startX + i * (slotSize + spacing), 0f);
            Image bg = slotGO.GetComponent<Image>();
            bg.color = Reposo;
            bg.raycastTarget = true;
            _bgs[i] = bg;

            // Con el inventario abierto, estos huecos tambien se pueden pulsar
            // para mover objetos entre la mochila y el cinturon.
            var button = slotGO.AddComponent<InventorySlotButton>();
            button.index = i;
            button.onClick = OnHotbarSlotClicked;

            // Linea roja bajo el elegido
            _lineas[i] = EstiloHud.Caja("Linea", rt, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 3f), EstiloHud.Rojo);

            // Icono del objeto
            GameObject iconGO = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            RectTransform irt = iconGO.GetComponent<RectTransform>();
            irt.SetParent(rt, false);
            irt.sizeDelta = new Vector2(slotSize * 0.8f, slotSize * 0.8f);
            irt.anchoredPosition = Vector2.zero;
            Image icon = iconGO.GetComponent<Image>();
            icon.preserveAspect = true;
            icon.raycastTarget = false;   // que el clic llegue al fondo del hueco
            icon.enabled = false;
            _icons[i] = icon;

            var centro = new Vector2(0.5f, 0.5f);
            var dentro = new Vector2(slotSize - 10f, slotSize - 8f);
            _counts[i] = EstiloHud.Rotulo("Count", rt, centro, Vector2.zero, dentro, 18, TextAnchor.LowerRight, EstiloHud.Texto);
            _teclas[i] = EstiloHud.Rotulo("Key", rt, centro, Vector2.zero, dentro, 13, TextAnchor.UpperLeft, EstiloHud.Tenue);
            _teclas[i].text = (i + 1).ToString();
        }
    }

    // Grises casi opacos: en espacio lineal el blanco translucido se ve demasiado claro
    private static readonly Color Reposo = new Color(0.02f, 0.025f, 0.035f, 0.66f);
    private static readonly Color Elegido = new Color(0.13f, 0.135f, 0.15f, 0.92f);

    // El hueco elegido se levanta; si no se toca nada, el cinturon se apaga un poco
    private void Animar()
    {
        int sel = inventory != null ? inventory.SelectedIndex : -1;
        ItemData item = sel >= 0 ? inventory.GetItemAt(sel) : null;
        string nombre = item != null ? item.itemName : "";
        if (sel != _elegidoVisto || nombre != _nombreVisto)
        {
            _elegidoVisto = sel;
            _nombreVisto = nombre;
            _nombre.text = nombre.ToUpper();
            _cambioEn = Time.unscaledTime;
        }

        float dt = Time.unscaledDeltaTime, hace = Time.unscaledTime - _cambioEn;
        bool despierto = UIState.InventoryOpen || hace < 4f;
        _grupo.alpha = Mathf.MoveTowards(_grupo.alpha, despierto ? 1f : 0.6f, dt * (despierto ? 6f : 0.8f));
        Color c = EstiloHud.Texto;
        c.a = Mathf.Clamp01(2.6f - hace);
        _nombre.color = c;

        for (int i = 0; i < _bgs.Length; i++)
        {
            _t[i] = Mathf.MoveTowards(_t[i], i == sel ? 1f : 0f, dt * 8f);
            float k = EstiloMenu.Frenada(_t[i]);
            _bgs[i].color = Color.Lerp(Reposo, Elegido, k);
            _bgs[i].rectTransform.anchoredPosition = new Vector2(_bgs[i].rectTransform.anchoredPosition.x, 5f * k);
            _lineas[i].rectTransform.sizeDelta = new Vector2(slotSize * k, 3f);
            _teclas[i].color = Color.Lerp(EstiloHud.Tenue, EstiloHud.Texto, k);
        }
    }

    void Refresh()
    {
        for (int i = 0; i < _bgs.Length; i++)
        {
            Inventory.SlotData slot = inventory.GetSlot(i);
            ItemData item = inventory.GetItemAt(i);

            if (!slot.IsEmpty && item != null)
            {
                _icons[i].enabled = item.icon != null;
                _icons[i].sprite = item.icon;
                _counts[i].text = slot.count > 1 ? slot.count.ToString() : "";
            }
            else
            {
                _icons[i].enabled = false;
                _counts[i].text = "";
            }
        }
    }
}
