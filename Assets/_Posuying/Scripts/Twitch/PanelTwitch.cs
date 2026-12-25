using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Lo del chat de Twitch en la pantalla de juego, a la derecha: la votacion con sus votos
// y el tiempo que queda, quien ha ganado, y debajo los efectos que siguen en marcha.
//
// Lo ven todos los jugadores (y, a traves de quien retransmite, los espectadores: por eso
// dice que hay que escribir). Lo crea ModoTwitch; se construye solo, con el estilo del HUD.
public class PanelTwitch : MonoBehaviour
{
    /// <summary>El morado de Twitch, algo mas claro para leerse sobre la bruma.</summary>
    public static readonly Color Morado = new Color(0.67f, 0.50f, 1f, 1f);

    private const float Ancho = 340f, AltoOpcion = 42f, AltoEfecto = 34f;
    private static readonly Vector2 ArribaDer = Vector2.one, ArribaIzq = new Vector2(0f, 1f), AbajoIzq = Vector2.zero;

    private class Opcion
    {
        public CanvasGroup grupo;
        public Image barra, borde;
        public Text nombre, votos;
        public float vista;
    }

    private class Efecto
    {
        public GameObject raiz;
        public Text nombre, segundos;
        public Image barra;
    }

    private GameObject _raiz;
    private CanvasGroup _todo, _voto;
    private RectTransform _votoCaja, _efectosCaja;
    private Text _titulo, _pie, _estado;
    private RectTransform _tiempo;
    private readonly Opcion[] _opciones = new Opcion[3];
    private readonly List<Efecto> _efectos = new List<Efecto>();
    private int _numero;
    private float _t, _parpadeo;

    void Update()
    {
        var modo = ModoTwitch.Instance;
        bool fin = MatchManager.Instance != null && MatchManager.Instance.MatchOver;
        bool ver = ModoTwitch.Activo && NetworkPlayer.LocalPlayer != null && SalaEspera.EnJuego && !fin &&
                   !UIState.NetMenuOpen && !ModoArcade.SinMapa;
        if (_raiz == null)
        {
            if (!ver) return;
            Construir();
        }
        float dt = Time.unscaledDeltaTime;
        _todo.alpha = Mathf.MoveTowards(_todo.alpha, ver ? 1f : 0f, dt * (ver ? 3f : 8f));
        if (_raiz.activeSelf != _todo.alpha > 0f) _raiz.SetActive(_todo.alpha > 0f);
        if (!ver) return;

        Votacion(modo, dt);
        Efectos(modo);

        // Solo si algo va mal: que se sepa por que no pasa nada
        string estado = modo.Parado ? "Chat en pausa" :
                        modo.Estado == EstadoTwitch.SinConexion ? "Twitch: sin conexión" :
                        modo.Estado == EstadoTwitch.CanalNoExiste ? "Twitch: no existe el canal" : "";
        if (_estado.text != estado) _estado.text = estado;
    }

    void OnDestroy() { if (_raiz != null) Destroy(_raiz); }

    // ---------- Votacion ----------

    private void Votacion(ModoTwitch modo, float dt)
    {
        var v = modo.Voto;
        bool hay = v.numero != 0;
        _t = Mathf.MoveTowards(_t, hay ? 1f : 0f, dt / 0.35f);
        float k = EstiloMenu.Frenada(_t);
        _voto.alpha = k;
        _votoCaja.anchoredPosition = new Vector2((1f - k) * 60f, 0f);
        if (!hay) return;   // se va con lo ultimo que ponia

        if (v.numero != _numero)
        {
            _numero = v.numero;
            _pie.text = "Escribe <color=#EDE8E0>1</color>, <color=#EDE8E0>2</color> o <color=#EDE8E0>3</color> en el chat de " + modo.Canal;
            for (int i = 0; i < 3; i++)
            {
                var f = EventosTwitch.De(v.Opcion(i));
                _opciones[i].nombre.text = f != null ? f.nombre : "";
                _opciones[i].vista = 0f;
            }
        }

        bool cerrada = v.gana != EventoTwitch.Ninguno;
        string titulo = EstiloMenu.Espaciado(cerrada ? "EL CHAT HA DECIDIDO" : "EL CHAT DECIDE");
        if (_titulo.text != titulo) _titulo.text = titulo;
        _tiempo.sizeDelta = new Vector2(cerrada ? 0f : Ancho * Mathf.Clamp01(modo.SegundosDeVoto / modo.segundosVotacion), 3f);
        _parpadeo = cerrada ? _parpadeo + dt : 0f;

        for (int i = 0; i < 3; i++)
        {
            var o = _opciones[i];
            var f = EventosTwitch.De(v.Opcion(i));
            bool gana = cerrada && v.Opcion(i) == v.gana;
            float parte = v.Total > 0 ? (float)v.Votos(i) / v.Total : 0f;
            o.vista = Mathf.Lerp(o.vista, parte, 1f - Mathf.Exp(-8f * dt));
            Color c = f != null && f.bueno ? EstiloHud.Verde : EstiloHud.Rojo;
            o.barra.rectTransform.sizeDelta = new Vector2((Ancho - 44f) * (gana ? 1f : o.vista), AltoOpcion - 6f);
            float brillo = gana ? 0.55f + 0.25f * Mathf.Cos(_parpadeo * 9f) * Mathf.Clamp01(1.5f - _parpadeo) : 0.38f;
            o.barra.color = EstiloHud.Alfa(c, brillo);
            o.borde.color = c;
            o.grupo.alpha = !cerrada || gana ? 1f : 0.3f;
            string votos = v.Total > 0 ? Mathf.RoundToInt(parte * 100f) + " %" : "";
            if (o.votos.text != votos) o.votos.text = votos;
        }
    }

    // ---------- Efectos en marcha ----------

    private void Efectos(ModoTwitch modo)
    {
        // Suben al hueco de la votacion cuando no la hay
        _efectosCaja.anchoredPosition = new Vector2(0f, Mathf.Lerp(0f, -(76f + 3f * AltoOpcion), EstiloMenu.Frenada(_t)));

        var lista = modo.Efectos;
        double reloj = modo.NetworkManager.ServerTime.Time;
        int n = 0;
        for (int i = 0; i < lista.Count; i++)
        {
            float queda = (float)(lista[i].hasta - reloj);
            var f = EventosTwitch.De(lista[i].tipo);
            if (queda <= 0f || f == null) continue;
            if (_efectos.Count <= n) _efectos.Add(CrearEfecto(n));
            var e = _efectos[n++];
            if (!e.raiz.activeSelf) e.raiz.SetActive(true);
            if (e.nombre.text != f.nombre) e.nombre.text = f.nombre;
            string s = Mathf.CeilToInt(queda) + " s";
            if (e.segundos.text != s) e.segundos.text = s;
            e.barra.color = f.bueno ? EstiloHud.Verde : EstiloHud.Rojo;
            e.barra.rectTransform.sizeDelta = new Vector2(220f * Mathf.Clamp01(queda / Mathf.Max(1f, lista[i].dura)), 3f);
        }
        for (int i = n; i < _efectos.Count; i++) if (_efectos[i].raiz.activeSelf) _efectos[i].raiz.SetActive(false);
    }

    // ---------- Construccion ----------

    private void Construir()
    {
        _raiz = new GameObject("HudTwitch", typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
        var canvas = _raiz.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = -9;   // por debajo de menus e inventario
        var escala = _raiz.GetComponent<CanvasScaler>();
        escala.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        escala.referenceResolution = new Vector2(1920f, 1080f);
        escala.matchWidthOrHeight = 1f;
        _todo = _raiz.GetComponent<CanvasGroup>();
        _todo.alpha = 0f;
        _todo.interactable = _todo.blocksRaycasts = false;

        var marco = EstiloHud.Nodo("Marco", _raiz.transform, ArribaDer, new Vector2(-40f, -130f), new Vector2(Ancho, 10f));
        _estado = EstiloHud.Rotulo("Estado", marco, ArribaDer, new Vector2(0f, 28f), new Vector2(Ancho, 22f), 15,
                                   TextAnchor.MiddleRight, EstiloHud.Ambar, false);

        _votoCaja = EstiloHud.Nodo("Votacion", marco, ArribaDer, Vector2.zero, new Vector2(Ancho, 64f + 3f * AltoOpcion));
        _voto = _votoCaja.gameObject.AddComponent<CanvasGroup>();
        _voto.alpha = 0f;
        EstiloHud.Caja("Fondo", _votoCaja, ArribaDer, new Vector2(10f, 6f), new Vector2(Ancho + 20f, 76f + 3f * AltoOpcion), EstiloHud.Fondo);
        _titulo = EstiloHud.Rotulo("Titulo", _votoCaja, ArribaIzq, Vector2.zero, new Vector2(Ancho, 24f), 15, TextAnchor.MiddleLeft, Morado);
        EstiloHud.Caja("TiempoFondo", _votoCaja, ArribaIzq, new Vector2(0f, -28f), new Vector2(Ancho, 3f), EstiloHud.FondoBarra);
        _tiempo = EstiloHud.Caja("Tiempo", _votoCaja, ArribaIzq, new Vector2(0f, -28f), new Vector2(Ancho, 3f), Morado).rectTransform;

        for (int i = 0; i < 3; i++)
        {
            var fila = EstiloHud.Nodo("Opcion" + (i + 1), _votoCaja, ArribaIzq, new Vector2(0f, -38f - i * AltoOpcion), new Vector2(Ancho, AltoOpcion - 6f));
            var o = _opciones[i] = new Opcion { grupo = fila.gameObject.AddComponent<CanvasGroup>() };
            float alto = AltoOpcion - 6f;
            EstiloHud.Caja("NumeroFondo", fila, ArribaIzq, Vector2.zero, new Vector2(36f, alto), EstiloHud.FondoBarra);
            EstiloHud.Rotulo("Numero", fila, ArribaIzq, Vector2.zero, new Vector2(36f, alto), 22, TextAnchor.MiddleCenter, EstiloHud.Texto).text = (i + 1).ToString();
            EstiloHud.Caja("BarraFondo", fila, ArribaIzq, new Vector2(44f, 0f), new Vector2(Ancho - 44f, alto), EstiloHud.FondoBarra);
            o.barra = EstiloHud.Caja("Barra", fila, ArribaIzq, new Vector2(44f, 0f), new Vector2(0f, alto), EstiloHud.Verde);
            o.borde = EstiloHud.Caja("Borde", fila, ArribaIzq, new Vector2(44f, 0f), new Vector2(3f, alto), EstiloHud.Verde);
            o.nombre = EstiloHud.Rotulo("Nombre", fila, ArribaIzq, new Vector2(56f, 0f), new Vector2(Ancho - 120f, alto), 17, TextAnchor.MiddleLeft, EstiloHud.Texto, false);
            o.votos = EstiloHud.Rotulo("Votos", fila, ArribaDer, new Vector2(-10f, 0f), new Vector2(64f, alto), 17, TextAnchor.MiddleRight, EstiloHud.Texto);
        }
        _pie = EstiloHud.Rotulo("Pie", _votoCaja, ArribaIzq, new Vector2(0f, -36f - 3f * AltoOpcion), new Vector2(Ancho, 24f), 14,
                                TextAnchor.MiddleLeft, EstiloHud.Suave, false);

        _efectosCaja = EstiloHud.Nodo("Efectos", marco, ArribaDer, Vector2.zero, new Vector2(Ancho, 0f));
    }

    private Efecto CrearEfecto(int i)
    {
        var rt = EstiloHud.Nodo("Efecto" + i, _efectosCaja, ArribaDer, new Vector2(0f, -i * (AltoEfecto + 6f)), new Vector2(236f, AltoEfecto));
        EstiloHud.Caja("Fondo", rt, ArribaDer, Vector2.zero, new Vector2(236f, AltoEfecto), EstiloHud.Alfa(EstiloHud.Fondo, 0.85f));
        return new Efecto
        {
            raiz = rt.gameObject,
            nombre = EstiloHud.Rotulo("Nombre", rt, ArribaIzq, new Vector2(8f, -3f), new Vector2(170f, 24f), 15, TextAnchor.MiddleLeft, EstiloHud.Texto, false),
            segundos = EstiloHud.Rotulo("Segundos", rt, ArribaDer, new Vector2(-8f, -3f), new Vector2(60f, 24f), 15, TextAnchor.MiddleRight, EstiloHud.Suave),
            barra = EstiloHud.Caja("Barra", rt, AbajoIzq, new Vector2(8f, 3f), new Vector2(220f, 3f), EstiloHud.Verde)
        };
    }
}
