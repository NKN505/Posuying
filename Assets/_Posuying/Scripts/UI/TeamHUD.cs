using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Equipo, arriba a la izquierda: vidas compartidas (un rombo por vida) y debajo los
// companeros y NPC con su nombre y su vida. Se ve aunque esten lejos.
//
// Tu propia vida no sale aqui: esta abajo, en grande (HUD).
//
// Se pone en el Canvas; se construye sola.
public class TeamHUD : MonoBehaviour
{
    [Header("Referencias")]
    public Canvas canvas;

    [Header("Colocacion")]
    public Vector2 anchorPosition = new Vector2(20f, -50f);   // desde arriba a la izquierda

    private const float Ancho = 210f, AltoFila = 38f, LadoVida = 11f;

    private class Row
    {
        public GameObject root;
        public Text label, estado;
        public Image marca, fill;
        public float vista = -1f;
        public string nombre, textoEstado;
    }

    private RectTransform _container, _filas;
    private readonly List<Row> _rows = new List<Row>();
    private readonly List<Image> _vidas = new List<Image>();
    private int _vidasVistas = -1;
    private float _vidaPerdida;
    private bool _built;

    private static readonly Vector2 ArribaIzq = new Vector2(0f, 1f);

    void Update()
    {
        if (!_built)
        {
            TryBuild();
            return;
        }

        var players = NetworkPlayer.AllPlayers;
        var npcs = NpcSurvivor.All;

        // Ni fuera de partida, ni en la sala de espera, ni sobre los menus
        bool fin = MatchManager.Instance != null && MatchManager.Instance.MatchOver;
        bool ver = players.Count > 0 && SalaEspera.EnJuego && !fin && !UIState.NetMenuOpen && !ModoArcade.SinMapa;
        if (_container.gameObject.activeSelf != ver) _container.gameObject.SetActive(ver);
        if (!ver) return;

        Vidas();

        // Primero las personas y despues los NPC, para que la lista no baile
        // cuando un NPC muere y vuelve a salir.
        int filled = 0;
        for (int i = 0; i < players.Count; i++)
        {
            PlayerController player = players[i];
            if (player == null || player == NetworkPlayer.LocalPlayer) continue;

            var nombre = player.GetComponent<PlayerName>();
            var caida = player.GetComponent<PlayerDownedState>();
            string estado = caida == null ? "" : caida.IsOut ? "FUERA" : caida.IsDowned
                ? "ABATIDO " + Mathf.CeilToInt(caida.BleedRemaining) + " s" : "";
            UpdateRow(filled++, nombre != null ? nombre.Name : "Jugador", player.GetHealth(), player.GetMaxHealth(), estado, EstiloHud.Texto);
        }
        for (int i = 0; i < npcs.Count; i++)
        {
            NpcSurvivor npc = npcs[i];
            if (npc == null) continue;
            UpdateRow(filled++, npc.Name, npc.GetHealth(), npc.GetMaxHealth(), "", EstiloHud.Verde);
        }
        for (int i = filled; i < _rows.Count; i++)
            if (_rows[i].root.activeSelf) _rows[i].root.SetActive(false);
    }

    private void Vidas()
    {
        int vidas = MatchManager.Instance != null ? MatchManager.Instance.Lives : 0;
        int huecos = MatchManager.Instance != null ? Mathf.Max(MatchManager.Instance.coopLives, vidas) : 0;
        while (_vidas.Count < huecos)
        {
            var v = EstiloHud.Caja("Vida", _container, ArribaIzq, new Vector2(74f + _vidas.Count * 20f, -11f),
                                   Vector2.one * LadoVida, EstiloHud.Texto);
            v.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            v.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            _vidas.Add(v);
        }

        if (vidas != _vidasVistas)
        {
            if (_vidasVistas > vidas) _vidaPerdida = 1f;
            _vidasVistas = vidas;
        }
        _vidaPerdida = Mathf.MoveTowards(_vidaPerdida, 0f, Time.unscaledDeltaTime * 0.8f);
        Color llena = vidas <= 1 ? EstiloHud.Rojo : vidas == 2 ? EstiloHud.Ambar : EstiloHud.Texto;
        for (int i = 0; i < _vidas.Count; i++)
        {
            bool queda = i < vidas;
            // La que se acaba de perder se apaga en rojo
            bool ultima = i == vidas && _vidaPerdida > 0f;
            _vidas[i].color = queda ? llena : ultima ? Color.Lerp(new Color(0.12f, 0.125f, 0.14f, 0.8f), EstiloHud.Rojo, _vidaPerdida)
                                                     : new Color(0.12f, 0.125f, 0.14f, 0.8f);
            _vidas[i].rectTransform.localScale = Vector3.one * (ultima ? 1f + _vidaPerdida * 0.8f : 1f);
        }
    }

    private void TryBuild()
    {
        if (canvas == null)
            canvas = GetComponentInParent<Canvas>() ?? FindFirstObjectByType<Canvas>();
        if (canvas == null) return;

        _container = EstiloHud.Nodo("Equipo", canvas.transform, ArribaIzq, anchorPosition, new Vector2(Ancho, 24f));
        _container.SetAsFirstSibling();   // nunca por encima de un menu
        EstiloHud.Rotulo("Titulo", _container, ArribaIzq, Vector2.zero, new Vector2(70f, 22f), 14,
                         TextAnchor.MiddleLeft, EstiloHud.Suave).text = EstiloMenu.Espaciado("VIDAS");
        _filas = EstiloHud.Nodo("Companeros", _container, ArribaIzq, new Vector2(0f, -34f), new Vector2(Ancho, 0f));
        _built = true;
    }

    private Row CreateRow(int index)
    {
        var rt = EstiloHud.Nodo("Companero" + index, _filas, ArribaIzq, new Vector2(0f, -index * (AltoFila + 6f)), new Vector2(Ancho, AltoFila));
        EstiloHud.Caja("Fondo", rt, ArribaIzq, Vector2.zero, new Vector2(Ancho + 40f, AltoFila),
                       EstiloHud.Alfa(EstiloHud.Fondo, 0.8f), EstiloHud.FranjaIzquierda);
        var r = new Row { root = rt.gameObject };
        r.marca = EstiloHud.Caja("Marca", rt, ArribaIzq, Vector2.zero, new Vector2(3f, AltoFila), EstiloHud.Texto);
        r.label = EstiloHud.Rotulo("Nombre", rt, ArribaIzq, new Vector2(12f, -4f), new Vector2(Ancho - 12f, 20f), 16, TextAnchor.MiddleLeft, EstiloHud.Texto);
        r.estado = EstiloHud.Rotulo("Estado", rt, new Vector2(1f, 1f), new Vector2(0f, -4f), new Vector2(110f, 20f), 13, TextAnchor.MiddleRight, EstiloHud.Rojo);
        EstiloHud.Caja("BarraFondo", rt, ArribaIzq, new Vector2(12f, -28f), new Vector2(Ancho - 12f, 5f), EstiloHud.FondoBarra);
        r.fill = EstiloHud.Caja("Barra", rt, ArribaIzq, new Vector2(12f, -28f), new Vector2(Ancho - 12f, 5f), EstiloHud.Hueso);
        return r;
    }

    private void UpdateRow(int i, string nombre, float vida, float max, string estado, Color color)
    {
        while (_rows.Count <= i) _rows.Add(CreateRow(_rows.Count));
        Row r = _rows[i];
        if (!r.root.activeSelf) { r.root.SetActive(true); r.vista = -1f; }

        float f = max > 0f ? Mathf.Clamp01(vida / max) : 0f;
        r.vista = r.vista < 0f ? f : Mathf.MoveTowards(r.vista, f, Time.unscaledDeltaTime * 1.5f);
        if (r.nombre != nombre) r.label.text = r.nombre = nombre;
        if (r.textoEstado != estado) r.estado.text = r.textoEstado = estado;

        bool mal = estado.Length > 0;
        r.label.color = mal ? EstiloHud.Suave : color;
        r.marca.color = mal ? EstiloHud.Rojo : color;
        r.fill.color = EstiloHud.ColorVida(f);
        r.fill.rectTransform.sizeDelta = new Vector2((Ancho - 12f) * r.vista, 5f);
    }
}
