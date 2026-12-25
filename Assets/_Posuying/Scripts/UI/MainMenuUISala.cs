using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Sala de espera: la parte de interfaz (el resto de MainMenuUI esta en MainMenuUI.cs).
//
//   - arriba a la izquierda, el titulo y cuantos sois;
//   - arriba a la derecha, el codigo de la partida, para pasarlo;
//   - abajo, PERSONALIZAR, el boton principal (LISTO / EMPEZAR) y SALIR;
//   - la TAQUILLA: un panel a la derecha para elegir traje, color y accesorios.
//     Mientras esta abierta, la camara se acerca a tu personaje (SalaEspera) y se
//     le puede girar arrastrando.
//
// A los jugadores se les ve en 3D detras de todo esto, en el plato (PlatoSala).
public partial class MainMenuUI
{
    private RectTransform _sala, _salaArriba, _salaCodigoCaja, _salaBarra;
    private CanvasGroup _salaArribaGrupo, _salaCodigoGrupo, _salaBarraGrupo;
    private Text _salaTitulo, _salaSubtitulo, _salaCodigo, _salaAviso, _salaBotonTexto;
    private GameObject _salaBoton, _salaCopiar;
    private Button _salaBotonComp, _salaPersonalizar;
    private BotonMenu _salaBotonEstilo;

    // ---------- Taquilla ----------
    private const float AnchoTaquilla = 540f;

    /// <summary>La taquilla esta abierta (NetworkUI la cierra con Escape antes de abrir la pausa).</summary>
    public bool TaquillaAbierta => _taquillaAbierta;

    private bool _taquillaAbierta;
    private float _taquillaT;                       // 0 cerrada, 1 abierta (animado)
    private RectTransform _taquilla;
    private CanvasGroup _taquillaGrupo;
    private readonly List<BotonMenu> _botonesTraje = new List<BotonMenu>();
    private readonly List<Text> _nombresTraje = new List<Text>();
    private readonly List<BotonMenu> _botonesColor = new List<BotonMenu>();
    private Text _rotuloColor;
    private readonly List<KeyValuePair<int, BotonMenu>>[] _botonesAccesorio =
        new List<KeyValuePair<int, BotonMenu>>[CatalogoAspecto.Ranuras];
    private bool _girando;
    private Vector3 _ratonAntes;

    private static readonly Color MarcoReposo = new Color(0.15f, 0.16f, 0.18f, 1f);

    private void BuildSala()
    {
        _sala = NewRect("Sala", _root, Vector2.zero);
        Estirar(_sala);
        _sala.gameObject.SetActive(false);

        // Arriba a la izquierda: titulo y cuantos sois
        _salaArriba = NewRect("Arriba", _sala, new Vector2(900f, 110f));
        Anclar(_salaArriba, new Vector2(0f, 1f), new Vector2(72f, -52f));
        _salaArribaGrupo = _salaArriba.gameObject.AddComponent<CanvasGroup>();
        _salaTitulo = Label("Titulo", "SALA DE ESPERA", _salaArriba, new Vector2(0f, 24f), new Vector2(900f, 60f),
            46, TextAnchor.MiddleLeft, Color.white);
        _salaSubtitulo = Label("Subtitulo", "", _salaArriba, new Vector2(0f, -24f), new Vector2(900f, 28f),
            18, TextAnchor.MiddleLeft, EstiloMenu.TextoSuave);

        // Arriba a la derecha: el codigo para pasarselo a los amigos
        _salaCodigoCaja = NewRect("Codigo", _sala, new Vector2(300f, 104f));
        Anclar(_salaCodigoCaja, new Vector2(1f, 1f), new Vector2(-72f, -52f));
        AddImage(_salaCodigoCaja, EstiloMenu.Panel);
        _salaCodigoGrupo = _salaCodigoCaja.gameObject.AddComponent<CanvasGroup>();
        Label("Rotulo", EstiloMenu.Espaciado("CÓDIGO DE LA PARTIDA"), _salaCodigoCaja, new Vector2(0f, 32f),
            new Vector2(280f, 20f), 12, TextAnchor.MiddleCenter, EstiloMenu.TextoSuave);
        _salaCodigo = Label("Valor", "", _salaCodigoCaja, new Vector2(0f, 4f), new Vector2(280f, 40f),
            30, TextAnchor.MiddleCenter, Color.white);
        _salaCodigo.font = EstiloMenu.Titulos;
        _salaCopiar = Button("Copiar", _salaCodigoCaja, new Vector2(0f, -32f), new Vector2(120f, 24f), () =>
        {
            if (onlineSession != null) Portapapeles.Copiar(onlineSession.JoinCode);
        }).gameObject;

        // Abajo: personalizar, el boton principal y salir
        _salaBarra = NewRect("Barra", _sala, new Vector2(880f, 84f));
        Anclar(_salaBarra, new Vector2(0.5f, 0f), new Vector2(0f, 76f));
        AddImage(_salaBarra, EstiloMenu.Panel);
        _salaBarraGrupo = _salaBarra.gameObject.AddComponent<CanvasGroup>();

        _salaPersonalizar = Button("PERSONALIZAR", _salaBarra, new Vector2(-300f, 0f), new Vector2(220f, 50f), AbrirTaquilla);

        Button principal = Button("ESTOY LISTO", _salaBarra, new Vector2(0f, 0f), new Vector2(300f, 58f), PulsarBotonSala, accentColor);
        _salaBoton = principal.gameObject;
        _salaBotonComp = principal;
        _salaBotonEstilo = principal.GetComponent<BotonMenu>();
        _salaBotonTexto = principal.GetComponentInChildren<Text>();
        _salaBotonTexto.resizeTextMaxSize = 22;
        _salaBotonTexto.fontSize = 22;

        Button("SALIR", _salaBarra, new Vector2(300f, 0f), new Vector2(180f, 44f),
            NetworkUI.LeaveGame, new Color(0.35f, 0.1f, 0.1f, 1f));

        _salaAviso = Label("Aviso", "", _salaBarra, new Vector2(0f, -62f), new Vector2(900f, 24f),
            14, TextAnchor.MiddleCenter, EstiloMenu.TextoSuave);

        BuildTaquilla();
        BuildTwitch();
    }

    private void BuildTaquilla()
    {
        _taquilla = NewRect("Taquilla", _sala, Vector2.zero);
        _taquilla.anchorMin = new Vector2(1f, 0f);
        _taquilla.anchorMax = new Vector2(1f, 1f);
        _taquilla.pivot = new Vector2(1f, 0.5f);
        _taquilla.sizeDelta = new Vector2(AnchoTaquilla, -144f);   // 72 de margen arriba y abajo
        _taquilla.anchoredPosition = new Vector2(AnchoTaquilla + 120f, 0f);
        AddImage(_taquilla, EstiloMenu.PanelFuerte);
        _taquillaGrupo = _taquilla.gameObject.AddComponent<CanvasGroup>();
        _taquillaGrupo.alpha = 0f;
        _taquillaGrupo.interactable = false;
        _taquillaGrupo.blocksRaycasts = false;

        // Filo de color a la izquierda, como el resto de paneles
        RectTransform filo = NewRect("Filo", _taquilla, new Vector2(4f, 0f));
        filo.anchorMin = new Vector2(0f, 0f);
        filo.anchorMax = new Vector2(0f, 1f);
        filo.pivot = new Vector2(0f, 0.5f);
        filo.anchoredPosition = Vector2.zero;
        AddImage(filo, EstiloMenu.Acento).raycastTarget = false;

        const float ancho = AnchoTaquilla - 72f;
        float y = 44f;

        Fila("Titulo", y, 50f, ancho, f =>
            Label("Texto", "TAQUILLA", f, Vector2.zero, new Vector2(ancho, 50f), 40, TextAnchor.MiddleLeft, Color.white));
        y += 50f;
        Fila("Subtitulo", y, 24f, ancho, f =>
            Label("Texto", "Así te verán tus compañeros", f, Vector2.zero, new Vector2(ancho, 24f), 16,
                TextAnchor.MiddleLeft, EstiloMenu.TextoSuave));
        y += 44f;
        Fila("Separador", y, 1f, ancho, f => AddImage(f, EstiloMenu.Linea).raycastTarget = false);
        y += 24f;

        var catalogo = CatalogoAspecto.Instancia;
        if (catalogo == null)
        {
            Fila("SinCatalogo", y, 40f, ancho, f =>
                Label("Texto", "Falta el catálogo de aspecto (Posuying > Personaje > Generar catálogo de aspecto).",
                    f, Vector2.zero, new Vector2(ancho, 40f), 14, TextAnchor.MiddleLeft, EstiloMenu.Aviso));
            return;
        }

        // ---- Traje: retratos ----
        Fila("RotuloTraje", y, 22f, ancho, f =>
            Label("Texto", EstiloMenu.Espaciado("TRAJE"), f, Vector2.zero, new Vector2(ancho, 22f), 15,
                TextAnchor.MiddleLeft, EstiloMenu.TextoSuave));
        y += 32f;
        int n = catalogo.trajes.Length;
        float paso = Mathf.Min(94f, (ancho + 10f) / Mathf.Max(1, n));
        float anchoRetrato = paso - 10f, altoRetrato = anchoRetrato * 1.25f;
        var filaTrajes = Fila("Trajes", y, altoRetrato + 28f, ancho, null);
        for (int i = 0; i < n; i++)
        {
            int indice = i;
            var traje = catalogo.trajes[i];
            float x = -ancho * 0.5f + paso * 0.5f + i * paso;

            var boton = Ficha("Traje" + i, filaTrajes, new Vector2(x, 14f), new Vector2(anchoRetrato, altoRetrato), () => ElegirTraje(indice));
            RectTransform dentro = NewRect("Fondo", boton.transform, new Vector2(anchoRetrato - 4f, altoRetrato - 4f));
            AddImage(dentro, EstiloMenu.Campo).raycastTarget = false;
            if (traje.icono != null)
            {
                RectTransform hijo = NewRect("Retrato", dentro, dentro.sizeDelta);
                var retrato = hijo.gameObject.AddComponent<RawImage>();
                retrato.texture = traje.icono;
                retrato.raycastTarget = false;
            }
            else
            {
                RectTransform muestra = NewRect("Muestra", dentro, dentro.sizeDelta * 0.6f);
                AddImage(muestra, traje.muestra).raycastTarget = false;
            }
            _botonesTraje.Add(boton);

            var nombre = Label("Nombre", traje.nombre, filaTrajes, new Vector2(x, -altoRetrato * 0.5f + 2f),
                new Vector2(paso, 20f), 13, TextAnchor.MiddleCenter, EstiloMenu.TextoSuave);
            _nombresTraje.Add(nombre);
        }
        y += altoRetrato + 44f;

        // ---- Color: muestras ----
        var filaRotuloColor = Fila("RotuloColor", y, 22f, ancho, f =>
            Label("Texto", EstiloMenu.Espaciado("COLOR"), f, Vector2.zero, new Vector2(ancho, 22f), 15,
                TextAnchor.MiddleLeft, EstiloMenu.TextoSuave));
        _rotuloColor = Label("Elegido", "", filaRotuloColor, Vector2.zero, new Vector2(ancho, 22f), 15,
            TextAnchor.MiddleRight, EstiloMenu.Texto);
        y += 32f;
        int nc = catalogo.colores.Length;
        float pasoColor = Mathf.Min(54f, (ancho + 10f) / Mathf.Max(1, nc));
        float lado = pasoColor - 10f;
        var filaColores = Fila("Colores", y, lado, ancho, null);
        for (int i = 0; i < nc; i++)
        {
            int indice = i;
            float x = -ancho * 0.5f + lado * 0.5f + i * pasoColor;
            var boton = Ficha("Color" + i, filaColores, new Vector2(x, 0f), new Vector2(lado, lado), () => ElegirColor(indice));
            RectTransform muestra = NewRect("Muestra", boton.transform, new Vector2(lado - 8f, lado - 8f));
            Color c = catalogo.colores[i].color;
            c.a = 1f;
            AddImage(muestra, c).raycastTarget = false;
            _botonesColor.Add(boton);
        }
        y += lado + 30f;

        // ---- Accesorios: solo las ranuras que tengan algo en el catalogo ----
        for (int r = 0; r < CatalogoAspecto.Ranuras; r++)
        {
            var ranura = (CatalogoAspecto.Ranura)r;
            List<int> lista = catalogo.AccesoriosDe(ranura);
            _botonesAccesorio[r] = new List<KeyValuePair<int, BotonMenu>>();
            if (lista.Count == 0) continue;

            string nombreRanura = ranura == CatalogoAspecto.Ranura.Cabeza ? "CABEZA"
                                : ranura == CatalogoAspecto.Ranura.Cara ? "CARA" : "ESPALDA";
            Fila("Rotulo" + nombreRanura, y, 22f, ancho, f =>
                Label("Texto", EstiloMenu.Espaciado(nombreRanura), f, Vector2.zero, new Vector2(ancho, 22f), 15,
                    TextAnchor.MiddleLeft, EstiloMenu.TextoSuave));
            y += 30f;
            var filaAcc = Fila("Accesorios" + nombreRanura, y, 34f, ancho, null);
            var opciones = new List<int> { DatosAspecto.Ninguno };
            opciones.AddRange(lista);
            float pasoAcc = Mathf.Min(140f, (ancho + 8f) / opciones.Count);
            for (int k = 0; k < opciones.Count; k++)
            {
                int indice = opciones[k];
                string texto = indice == DatosAspecto.Ninguno ? "Nada" : catalogo.accesorios[indice].nombre;
                float x = -ancho * 0.5f + (pasoAcc - 8f) * 0.5f + k * pasoAcc;
                var b = Button(texto, filaAcc, new Vector2(x, 0f), new Vector2(pasoAcc - 8f, 32f),
                    () => ElegirAccesorio(ranura, indice));
                _botonesAccesorio[r].Add(new KeyValuePair<int, BotonMenu>(indice, b.GetComponent<BotonMenu>()));
            }
            y += 50f;
        }

        // ---- Abajo: pista y cerrar ----
        RectTransform pie = NewRect("Pie", _taquilla, new Vector2(ancho, 96f));
        pie.anchorMin = pie.anchorMax = new Vector2(0.5f, 0f);
        pie.pivot = new Vector2(0.5f, 0f);
        pie.anchoredPosition = new Vector2(0f, 28f);
        Label("Pista", Plataforma.Tactil ? "Desliza el dedo sobre tu personaje para girarlo"
                                         : "Arrastra sobre tu personaje para girarlo",
            pie, new Vector2(0f, 30f), new Vector2(ancho, 22f), 14, TextAnchor.MiddleCenter, EstiloMenu.TextoTenue);
        Button("HECHO", pie, new Vector2(0f, -14f), new Vector2(220f, 46f), () => CerrarTaquilla());
    }

    // Una fila de la taquilla: anclada arriba, a 'y' pixeles del borde superior
    private RectTransform Fila(string nombre, float y, float alto, float ancho, System.Action<RectTransform> rellenar)
    {
        RectTransform f = NewRect(nombre, _taquilla, new Vector2(ancho, alto));
        f.anchorMin = f.anchorMax = new Vector2(0.5f, 1f);
        f.pivot = new Vector2(0.5f, 1f);
        f.anchoredPosition = new Vector2(0f, -y);
        rellenar?.Invoke(f);
        return f;
    }

    // Boton de la taquilla cuyo marco se ilumina al elegirlo (retrato o muestra de color)
    private BotonMenu Ficha(string nombre, Transform padre, Vector2 pos, Vector2 tam, UnityEngine.Events.UnityAction alPulsar)
    {
        RectTransform rt = NewRect(nombre, padre, tam);
        rt.anchoredPosition = pos;
        Image marco = AddImage(rt, MarcoReposo);
        var boton = rt.gameObject.AddComponent<Button>();
        boton.targetGraphic = marco;
        boton.transition = Selectable.Transition.None;
        boton.onClick.AddListener(alPulsar);
        boton.onClick.AddListener(PlayClick);
        rt.gameObject.AddComponent<UIHoverSound>().onEnter = PlayHover;
        var bm = rt.gameObject.AddComponent<BotonMenu>();
        bm.estilo = BotonMenu.Estilo.Normal;
        bm.fondo = marco;
        bm.FijarColorBase(MarcoReposo);
        return bm;
    }

    // ---------- Abrir y cerrar ----------

    public void AbrirTaquilla()
    {
        var sala = SalaEspera.Instance;
        if (sala == null || !sala.IsSpawned || MiAspecto() == null) return;
        CerrarTwitch();
        _taquillaAbierta = true;
        SalaEspera.TaquillaAbierta = true;
    }

    public void CerrarTaquilla(bool alInstante = false)
    {
        _taquillaAbierta = false;
        SalaEspera.TaquillaAbierta = false;
        _girando = false;
        if (alInstante)
        {
            _taquillaT = 0f;
            SalaEspera.GiroTaquilla = 0f;
            if (_taquilla != null) ColocarTaquilla();
            CerrarTwitch(true);
        }
    }

    private static AspectoJugador MiAspecto()
    {
        var yo = NetworkPlayer.LocalPlayer;
        var a = yo != null ? yo.GetComponent<AspectoJugador>() : null;
        return a != null && a.IsSpawned ? a : null;
    }

    private void ElegirTraje(int i)
    {
        var a = MiAspecto();
        if (a == null) return;
        var d = a.Actual;
        d.traje = i;
        a.Elegir(d);
    }

    private void ElegirColor(int i)
    {
        var a = MiAspecto();
        if (a == null) return;
        var d = a.Actual;
        d.color = i;
        a.Elegir(d);
    }

    private void ElegirAccesorio(CatalogoAspecto.Ranura ranura, int indice)
    {
        var a = MiAspecto();
        if (a == null) return;
        a.Elegir(a.Actual.ConAccesorio(ranura, indice));
    }

    // ---------- Cada fotograma ----------

    private void PulsarBotonSala()
    {
        var sala = SalaEspera.Instance;
        if (sala == null || !sala.IsSpawned) return;

        if (sala.IsServer) { PostUI(uiStart); sala.Empezar(); }
        else sala.CambiarListo();
    }

    private void UpdateSala()
    {
        var sala = SalaEspera.Instance;
        if (sala == null || !sala.IsSpawned) return;

        string codigo = onlineSession != null ? onlineSession.JoinCode : "";
        bool hayCodigo = !string.IsNullOrEmpty(codigo);
        // Si se esta retransmitiendo, el codigo no se ensena: se copia igual
        _salaCodigo.text = hayCodigo ? ModoTwitch.Tapar(codigo) : "LOCAL";
        _salaCopiar.SetActive(hayCodigo);

        // Llegue con la partida empezada: solo queda esperar
        bool esperando = sala.EsperandoPermiso || sala.FaseActual == SalaEspera.Fase.EnJuego;
        if (esperando && _taquillaAbierta) CerrarTaquilla();
        UpdateTwitch(esperando);
        _salaPersonalizar.gameObject.SetActive(!esperando);
        _salaPersonalizar.interactable = MiAspecto() != null;

        if (esperando)
        {
            _salaTitulo.text = "PARTIDA EN CURSO";
            _salaSubtitulo.text = "Esperando a que el anfitrión te deje entrar...";
            _salaBoton.SetActive(false);
            _salaAviso.text = "Si no responde en unos segundos, la solicitud se rechaza sola";
            AnimarSala();
            return;
        }

        int jugadores = sala.JugadoresEnSala();
        int faltan = sala.FaltanPorEstarListos();
        _salaBoton.SetActive(true);

        if (sala.FaseActual == SalaEspera.Fase.CuentaAtras)
        {
            _salaTitulo.text = "EMPIEZA EN  " + Mathf.CeilToInt(sala.SegundosParaEmpezar);
            _salaSubtitulo.text = "Preparaos";
        }
        else
        {
            _salaTitulo.text = "SALA DE ESPERA";
            _salaSubtitulo.text = jugadores + (jugadores == 1 ? " jugador" : " jugadores") +
                                  (faltan > 0 ? "   ·   faltan " + faltan + " por estar listos" : "   ·   todos listos");
        }

        string tecla = Controles.NombreTecla(Controles.Tecla(Accion.Chat));
        if (sala.IsServer)
        {
            bool puede = faltan == 0 && sala.FaseActual == SalaEspera.Fase.Sala;
            _salaBotonTexto.text = sala.FaseActual == SalaEspera.Fase.CuentaAtras ? "EMPEZANDO..." : "EMPEZAR PARTIDA";
            // Sin poder empezar, el boton se ve apagado (lo pinta BotonMenu)
            _salaBotonComp.interactable = puede;
            _salaBotonEstilo.QuitarColorBase();
            _salaAviso.text = faltan > 0
                ? "Eres el anfitrión: podrás empezar cuando todos estén listos.   " + tecla + ": chat"
                : "Eres el anfitrión: empieza cuando quieras.   " + tecla + ": chat";
        }
        else
        {
            bool listo = sala.LocalListo;
            _salaBotonTexto.text = listo ? "LISTO  (pulsa para cancelar)" : "ESTOY LISTO";
            _salaBotonComp.interactable = true;
            if (listo) _salaBotonEstilo.FijarColorBase(new Color(0.2f, 0.42f, 0.27f, 1f));
            else _salaBotonEstilo.QuitarColorBase();
            _salaAviso.text = (listo ? "Esperando a que el anfitrión empiece la partida." : "Marca LISTO cuando lo estés.") +
                              "   " + tecla + ": chat";
        }

        AnimarSala();
        UpdateTaquilla();
    }

    // La taquilla entra desde la derecha; el resto de la sala se aparta mientras tanto
    private void AnimarSala()
    {
        float objetivo = _taquillaAbierta ? 1f : 0f;
        _taquillaT = Mathf.MoveTowards(_taquillaT, objetivo, Time.unscaledDeltaTime / 0.35f);
        ColocarTaquilla();

        // Al cerrar, el personaje vuelve despacio a mirar a la camara
        if (!_taquillaAbierta)
            SalaEspera.GiroTaquilla = Mathf.MoveTowardsAngle(SalaEspera.GiroTaquilla, 0f, Time.unscaledDeltaTime * 240f);
    }

    private void ColocarTaquilla()
    {
        float k = EstiloMenu.Frenada(_taquillaT);
        _taquilla.anchoredPosition = new Vector2(Mathf.Lerp(AnchoTaquilla + 120f, -56f, k), 0f);
        _taquillaGrupo.alpha = k;
        bool abierta = _taquillaT > 0.5f;
        _taquillaGrupo.interactable = abierta;
        _taquillaGrupo.blocksRaycasts = abierta;

        float resto = 1f - Mathf.Max(k, EstiloMenu.Frenada(_twitchT));   // el panel de Twitch tambien los aparta
        foreach (var g in new[] { _salaArribaGrupo, _salaCodigoGrupo, _salaBarraGrupo, _twitchCajaGrupo })
        {
            if (g == null) continue;
            g.alpha = resto;
            g.interactable = resto > 0.5f;
            g.blocksRaycasts = resto > 0.5f;
        }
    }

    private void UpdateTaquilla()
    {
        if (!_taquillaAbierta && _taquillaT <= 0f) return;

        // B del mando tambien cierra (Escape lo atiende NetworkUI, antes que la pausa)
        if (_taquillaAbierta && Controles.BotonPulsado(BotonMando.Este)) { CerrarTaquilla(); return; }

        var catalogo = CatalogoAspecto.Instancia;
        if (catalogo == null) return;
        var a = MiAspecto();
        DatosAspecto d = a != null ? a.Actual : PreferenciasAspecto.Actual;

        for (int i = 0; i < _botonesTraje.Count; i++)
        {
            bool elegido = i == d.traje;
            _botonesTraje[i].FijarColorBase(elegido ? EstiloMenu.AcentoVivo : MarcoReposo);
            _nombresTraje[i].color = elegido ? EstiloMenu.Texto : EstiloMenu.TextoSuave;
        }
        for (int i = 0; i < _botonesColor.Count; i++)
            _botonesColor[i].FijarColorBase(i == d.color ? EstiloMenu.Texto : MarcoReposo);
        var tono = catalogo.ColorEn(d.color);
        if (_rotuloColor != null) _rotuloColor.text = tono != null ? tono.nombre : "";

        for (int r = 0; r < _botonesAccesorio.Length; r++)
        {
            if (_botonesAccesorio[r] == null) continue;
            int puesto = d.Accesorio((CatalogoAspecto.Ranura)r);
            foreach (var par in _botonesAccesorio[r])
                if (par.Value != null) par.Value.Marcado = par.Key == puesto;
        }

        GirarArrastrando();
    }

    // Arrastrar fuera del panel gira al personaje (raton o dedo: el dedo llega como raton)
    private void GirarArrastrando()
    {
        if (!_taquillaAbierta) { _girando = false; return; }

        bool sobreInterfaz = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        if (UnityEngine.Input.GetMouseButtonDown(0) && !sobreInterfaz)
        {
            _girando = true;
            _ratonAntes = UnityEngine.Input.mousePosition;
        }
        if (!UnityEngine.Input.GetMouseButton(0)) _girando = false;
        if (!_girando) return;

        float dx = UnityEngine.Input.mousePosition.x - _ratonAntes.x;
        _ratonAntes = UnityEngine.Input.mousePosition;
        SalaEspera.GiroTaquilla -= dx * (360f / Mathf.Max(400f, Screen.width * 0.6f));
    }
}
