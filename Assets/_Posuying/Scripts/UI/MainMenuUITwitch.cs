using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// El chat de Twitch en la sala de espera (el resto de MainMenuUI esta en MainMenuUI.cs):
//
//   - una tarjeta bajo el codigo, con el canal y si esta conectado. La ven todos;
//   - un panel a la derecha, solo para el anfitrion: canal, tono, lo que puede hacer el
//     chat y un texto para copiar y pegar en el. Entra y sale como la taquilla.
//
// Lo elegido lo lleva ModoTwitch, que lo comparte con todos y lo recuerda.
public partial class MainMenuUI
{
    private RectTransform _twitch, _twitchCaja;
    private CanvasGroup _twitchGrupo, _twitchCajaGrupo;
    private Text _twitchCajaTexto, _twitchEstado, _twitchTonoTexto, _twitchOrdenes, _twitchBotonTexto, _twitchCopiarTexto, _twitchConfigurarTexto;
    private GameObject _twitchConfigurar;
    private InputField _twitchCanal;
    private readonly BotonMenu[] _twitchTonos = new BotonMenu[3];
    private readonly Text[] _twitchPuede = new Text[3];
    private bool _twitchAbierto;
    private float _twitchT, _twitchCopiado = -9f;

    private static readonly string[] TonoNombre = { "SUAVE", "NORMAL", "CRUEL" };
    private static readonly string[] TonoTexto =
    {
        "Sobre todo os ayuda. Nada de enemigos especiales ni armas atascadas.",
        "De todo un poco: unas veces ayuda y otras fastidia.",
        "Va a por vosotros, y sin mucho descanso."
    };
    private static readonly byte[] PuedeBit = { ModoTwitch.Votos, ModoTwitch.Nombres, ModoTwitch.Ordenes };
    private static readonly string[] PuedeTexto = { "Votar lo que pasa", "Salir como zombis, con su nombre", "Dar órdenes directas" };

    /// <summary>El panel de Twitch esta abierto (NetworkUI lo cierra con Escape antes de abrir la pausa).</summary>
    public bool TwitchAbierto => _twitchAbierto;

    /// <summary>Se esta escribiendo en un cuadro de texto: las teclas son letras, no ordenes del juego.</summary>
    public static bool Escribiendo
    {
        get
        {
            var elegido = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            var cuadro = elegido != null ? elegido.GetComponent<InputField>() : null;
            return cuadro != null && cuadro.isFocused;
        }
    }

    private void BuildTwitch()
    {
        // ---- La tarjeta, debajo del codigo ----
        _twitchCaja = NewRect("Twitch", _sala, new Vector2(300f, 92f));
        Anclar(_twitchCaja, new Vector2(1f, 1f), new Vector2(-72f, -172f));
        AddImage(_twitchCaja, EstiloMenu.Panel);
        _twitchCajaGrupo = _twitchCaja.gameObject.AddComponent<CanvasGroup>();
        Label("Rotulo", EstiloMenu.Espaciado("TWITCH"), _twitchCaja, new Vector2(0f, 28f), new Vector2(280f, 20f), 12,
            TextAnchor.MiddleCenter, PanelTwitch.Morado);
        _twitchCajaTexto = Label("Estado", "", _twitchCaja, new Vector2(0f, 5f), new Vector2(284f, 22f), 15,
            TextAnchor.MiddleCenter, EstiloMenu.Texto);
        _twitchConfigurar = Button("Que juegue tu chat", _twitchCaja, new Vector2(0f, -26f), new Vector2(180f, 26f), AbrirTwitch).gameObject;
        _twitchConfigurarTexto = _twitchConfigurar.GetComponentInChildren<Text>();

        // ---- El panel ----
        _twitch = NewRect("PanelTwitch", _sala, Vector2.zero);
        _twitch.anchorMin = new Vector2(1f, 0f);
        _twitch.anchorMax = new Vector2(1f, 1f);
        _twitch.pivot = new Vector2(1f, 0.5f);
        _twitch.sizeDelta = new Vector2(AnchoTaquilla, -144f);
        AddImage(_twitch, EstiloMenu.PanelFuerte);
        _twitchGrupo = _twitch.gameObject.AddComponent<CanvasGroup>();
        RectTransform filo = NewRect("Filo", _twitch, new Vector2(4f, 0f));
        filo.anchorMin = Vector2.zero;
        filo.anchorMax = new Vector2(0f, 1f);
        filo.pivot = new Vector2(0f, 0.5f);
        filo.anchoredPosition = Vector2.zero;
        AddImage(filo, PanelTwitch.Morado).raycastTarget = false;

        const float w = AnchoTaquilla - 72f;
        float y = 44f;
        Texto("TWITCH", y, 50f, 40, Color.white); y += 50f;
        Texto("Tu chat también juega. Solo hace falta el nombre del canal.", y, 24f, 16, EstiloMenu.TextoSuave); y += 48f;

        Texto(EstiloMenu.Espaciado("CANAL"), y, 22f, 15, EstiloMenu.TextoSuave); y += 30f;
        var fila = FilaTwitch(y, 42f);
        _twitchCanal = Input("Canal", GameSettings.TwitchCanal, fila, new Vector2(-80f, 0f), new Vector2(w - 160f, 42f), false);
        _twitchCanal.characterLimit = 80;   // cabe la direccion entera, si la pegan
        var boton = Button("CONECTAR", fila, new Vector2(w * 0.5f - 74f, 0f), new Vector2(148f, 42f), PulsarConectar, accentColor);
        _twitchBotonTexto = boton.GetComponentInChildren<Text>();
        y += 48f;
        _twitchEstado = Texto("", y, 24f, 15, EstiloMenu.TextoSuave); y += 48f;

        Texto(EstiloMenu.Espaciado("TONO"), y, 22f, 15, EstiloMenu.TextoSuave); y += 30f;
        fila = FilaTwitch(y, 38f);
        for (int i = 0; i < 3; i++)
        {
            int tono = i;
            float paso = (w + 8f) / 3f;
            _twitchTonos[i] = Button(TonoNombre[i], fila, new Vector2((i - 1) * paso, 0f), new Vector2(paso - 8f, 38f),
                () => ModoTwitch.Instance.PonerTono((TonoTwitch)tono)).GetComponent<BotonMenu>();
        }
        y += 44f;
        _twitchTonoTexto = Texto("", y, 24f, 15, EstiloMenu.TextoSuave); y += 46f;

        Texto(EstiloMenu.Espaciado("EL CHAT PUEDE"), y, 22f, 15, EstiloMenu.TextoSuave); y += 30f;
        for (int i = 0; i < 3; i++)
        {
            byte bit = PuedeBit[i];
            fila = FilaTwitch(y, 34f);
            Label("Texto", PuedeTexto[i], fila, new Vector2(-50f, 0f), new Vector2(w - 100f, 34f), 16, TextAnchor.MiddleLeft, EstiloMenu.Texto);
            _twitchPuede[i] = Button("Sí", fila, new Vector2(w * 0.5f - 40f, 0f), new Vector2(80f, 30f), () =>
                ModoTwitch.Instance.PonerPuede(bit, (ModoTwitch.Instance.Puede & bit) == 0)).GetComponentInChildren<Text>();
            y += 40f;
        }
        y += 12f;
        _twitchOrdenes = Texto("", y, 66f, 14, EstiloMenu.TextoSuave);
        _twitchOrdenes.alignment = TextAnchor.UpperLeft;
        _twitchOrdenes.horizontalOverflow = HorizontalWrapMode.Wrap;

        RectTransform pie = NewRect("Pie", _twitch, new Vector2(w, 60f));
        pie.anchorMin = pie.anchorMax = pie.pivot = new Vector2(0.5f, 0f);
        pie.anchoredPosition = new Vector2(0f, 28f);
        _twitchCopiarTexto = Button("Copiar instrucciones para el chat", pie, new Vector2(-w * 0.5f + 140f, 0f), new Vector2(280f, 46f), () =>
        {
            var m = ModoTwitch.Instance;
            Portapapeles.Copiar(EventosTwitch.Instrucciones(m.Tono, Puede(0), Puede(1), Puede(2)));
            _twitchCopiado = Time.unscaledTime;
        }).GetComponentInChildren<Text>();
        Button("HECHO", pie, new Vector2(w * 0.5f - 80f, 0f), new Vector2(160f, 46f), () => CerrarTwitch());

        ColocarTwitch();
    }

    private RectTransform FilaTwitch(float y, float alto)
    {
        RectTransform f = NewRect("Fila", _twitch, new Vector2(AnchoTaquilla - 72f, alto));
        f.anchorMin = f.anchorMax = f.pivot = new Vector2(0.5f, 1f);
        f.anchoredPosition = new Vector2(0f, -y);
        return f;
    }

    private Text Texto(string texto, float y, float alto, int letra, Color color) =>
        Label("Texto", texto, FilaTwitch(y, alto), Vector2.zero, new Vector2(AnchoTaquilla - 72f, alto), letra, TextAnchor.MiddleLeft, color);

    private static bool Puede(int i) => (ModoTwitch.Instance.Puede & PuedeBit[i]) != 0;

    // ---------- Abrir y cerrar ----------

    public void AbrirTwitch()
    {
        var modo = ModoTwitch.Instance;
        if (modo == null || !modo.IsSpawned || !modo.IsServer) return;
        CerrarTaquilla();
        _twitchAbierto = true;
    }

    public void CerrarTwitch(bool alInstante = false)
    {
        _twitchAbierto = false;
        if (_twitchCanal != null && _twitchCanal.isFocused) _twitchCanal.DeactivateInputField();
        if (alInstante) { _twitchT = 0f; if (_twitch != null) ColocarTwitch(); }
    }

    private void ColocarTwitch()
    {
        float k = EstiloMenu.Frenada(_twitchT);
        _twitch.anchoredPosition = new Vector2(Mathf.Lerp(AnchoTaquilla + 120f, -56f, k), 0f);
        _twitchGrupo.alpha = k;
        _twitchGrupo.interactable = _twitchGrupo.blocksRaycasts = _twitchT > 0.5f;
    }

    private void PulsarConectar()
    {
        var modo = ModoTwitch.Instance;
        if (modo == null || !modo.IsSpawned) return;
        if (ModoTwitch.Activo) { modo.Encender(false, modo.Canal); return; }
        string canal = ChatTwitch.Limpiar(_twitchCanal.text);
        if (canal.Length == 0) { _twitchMal = true; return; }
        _twitchMal = false;
        _twitchCanal.text = canal;
        modo.Encender(true, canal);
    }

    private bool _twitchMal;    // lo escrito no puede ser un canal

    // ---------- Cada fotograma ----------

    private void UpdateTwitch(bool esperando)
    {
        var modo = ModoTwitch.Instance;
        bool hay = modo != null && modo.IsSpawned && !esperando;
        if (_twitchAbierto && (!hay || !modo.IsServer)) CerrarTwitch();
        _twitchT = Mathf.MoveTowards(_twitchT, _twitchAbierto ? 1f : 0f, Time.unscaledDeltaTime / 0.35f);
        ColocarTwitch();

        // Los invitados solo ven la tarjeta si el chat juega
        bool tarjeta = hay && (modo.IsServer || ModoTwitch.Activo);
        if (_twitchCaja.gameObject.activeSelf != tarjeta) _twitchCaja.gameObject.SetActive(tarjeta);
        if (!tarjeta) return;

        string canal = modo.Canal;
        Color color;
        string estado = EstadoDeTwitch(modo, out color);
        _twitchConfigurar.SetActive(modo.IsServer);
        _twitchConfigurarTexto.text = ModoTwitch.Activo ? "Cambiar" : "Que juegue tu chat";
        _twitchCajaTexto.text = ModoTwitch.Activo ? canal + "  ·  " + TonoNombre[(int)modo.Tono].ToLowerInvariant() : "El chat no participa";
        _twitchCajaTexto.color = ModoTwitch.Activo ? color : EstiloMenu.TextoSuave;
        if (_twitchT <= 0f) return;

        if (_twitchAbierto && Controles.BotonPulsado(BotonMando.Este)) { CerrarTwitch(); return; }

        _twitchBotonTexto.text = ModoTwitch.Activo ? "DESCONECTAR" : "CONECTAR";
        _twitchCanal.interactable = !ModoTwitch.Activo;
        _twitchEstado.text = _twitchMal && !ModoTwitch.Activo ? "Escribe el nombre del canal tal y como sale en twitch.tv" : estado;
        _twitchEstado.color = _twitchMal && !ModoTwitch.Activo ? EstiloMenu.Error : color;
        for (int i = 0; i < 3; i++)
        {
            _twitchTonos[i].Marcado = i == (int)modo.Tono;
            _twitchPuede[i].text = Puede(i) ? "Sí" : "No";
            _twitchPuede[i].color = Puede(i) ? EstiloMenu.Ok : EstiloMenu.TextoSuave;
        }
        _twitchTonoTexto.text = TonoTexto[(int)modo.Tono];
        _twitchOrdenes.text = Puede(2) ? "Órdenes:  " + EventosTwitch.ListaOrdenes(modo.Tono) +
                                         "\nLos moderadores tienen !parar y !seguir." : "Los moderadores tienen !parar y !seguir.";
        _twitchCopiarTexto.text = Time.unscaledTime - _twitchCopiado < 2f ? "¡Copiado! Pégalo en tu chat" : "Copiar instrucciones para el chat";
    }

    private static string EstadoDeTwitch(ModoTwitch modo, out Color color)
    {
        color = EstiloMenu.TextoSuave;
        if (!ModoTwitch.Activo) return "Sin conectar";
        switch (modo.Estado)
        {
            case EstadoTwitch.Conectado:
                color = EstiloMenu.Ok;
                return "Conectado" + (modo.IsServer ? "  ·  " + ChatTwitch.Mensajes + (ChatTwitch.Mensajes == 1 ? " mensaje" : " mensajes") : "");
            case EstadoTwitch.CanalNoExiste: color = EstiloMenu.Error; return "No encuentro ese canal: revisa el nombre";
            case EstadoTwitch.SinConexion: color = EstiloMenu.Aviso; return "Sin conexión con Twitch: reintentando";
            default: return "Conectando...";
        }
    }
}
