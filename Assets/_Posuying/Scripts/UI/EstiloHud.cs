using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;

// Piezas comunes del HUD de partida, para que todo parezca del mismo juego: mismos
// colores y letra que los menus (EstiloMenu), sin cajas negras ni Arial.
//
//   - Con Canvas: Nodo, Caja, Rotulo y las texturas (Circulo, Franja, Arco...).
//   - Con OnGUI (chat, marcas, ayuda...): Gui, Etiqueta, FranjaGui, TeclaGui, BotonGui.
public static class EstiloHud
{
    // ---------- Colores ----------

    public static readonly Color Texto = EstiloMenu.Texto;
    public static readonly Color Suave = new Color(0.93f, 0.91f, 0.88f, 0.66f);
    public static readonly Color Tenue = new Color(0.93f, 0.91f, 0.88f, 0.38f);
    public static readonly Color Rojo = new Color(0.86f, 0.25f, 0.19f, 1f);
    public static readonly Color Ambar = new Color(0.95f, 0.72f, 0.40f, 1f);
    public static readonly Color Verde = new Color(0.56f, 0.80f, 0.60f, 1f);
    public static readonly Color Fondo = new Color(0.02f, 0.025f, 0.035f, 0.72f);
    public static readonly Color FondoBarra = new Color(0.02f, 0.025f, 0.035f, 0.80f);
    public static readonly Color Hueso = new Color(0.86f, 0.84f, 0.80f, 1f);   // barra de vida sana

    /// <summary>Color de una vida segun lo que queda: hueso, ambar y rojo.</summary>
    public static Color ColorVida(float fraccion)
    {
        if (fraccion <= 0.3f) return Rojo;
        return Color.Lerp(Ambar, Hueso, Mathf.InverseLerp(0.35f, 0.6f, fraccion));
    }

    public static Color Alfa(Color c, float a) { c.a *= a; return c; }

    // ---------- Canvas ----------

    /// <summary>Rect con el ancla y el pivote en la misma esquina (0-1): 'pos' se mide desde ella.</summary>
    public static RectTransform Nodo(string nombre, Transform padre, Vector2 esquina, Vector2 pos, Vector2 tam)
    {
        var rt = new GameObject(nombre, typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(padre, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = esquina;
        rt.anchoredPosition = pos;
        rt.sizeDelta = tam;
        return rt;
    }

    public static Image Caja(string nombre, Transform padre, Vector2 esquina, Vector2 pos, Vector2 tam, Color color, Sprite sprite = null)
    {
        var img = Nodo(nombre, padre, esquina, pos, tam).gameObject.AddComponent<Image>();
        img.color = color;
        img.sprite = sprite;
        if (sprite != null && sprite.border != Vector4.zero) img.type = Image.Type.Sliced;
        img.raycastTarget = false;
        return img;
    }

    public static Text Rotulo(string nombre, Transform padre, Vector2 esquina, Vector2 pos, Vector2 tam,
                              int letra, TextAnchor ancla, Color color, bool titulos = true)
    {
        var t = Nodo(nombre, padre, esquina, pos, tam).gameObject.AddComponent<Text>();
        Vestir(t, letra, ancla, color, titulos);
        return t;
    }

    public static void Vestir(Text t, int letra, TextAnchor ancla, Color color, bool titulos = true)
    {
        t.font = titulos ? EstiloMenu.Titulos : EstiloMenu.TextoFuente;
        t.fontSize = letra;
        t.alignment = ancla;
        t.color = color;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        var s = t.gameObject.AddComponent<Shadow>();
        s.effectColor = new Color(0f, 0f, 0f, 0.75f);
        s.effectDistance = new Vector2(1.5f, -1.5f);
    }

    // ---------- Texturas hechas por codigo ----------

    private static readonly Dictionary<string, Texture2D> _tex = new Dictionary<string, Texture2D>();
    private static readonly Dictionary<string, Sprite> _spr = new Dictionary<string, Sprite>();

    // alfa(u, v) con u, v de 0 a 1 (v hacia arriba)
    private static Texture2D Tex(string clave, int w, int h, System.Func<float, float, float> alfa)
    {
        if (_tex.TryGetValue(clave, out var t) && t != null) return t;
        t = new Texture2D(w, h, TextureFormat.RGBA32, h > 1)   // con mipmaps: se dibujan mucho mas pequenas
        { filterMode = h > 1 ? FilterMode.Trilinear : FilterMode.Bilinear, name = "Hud" + clave, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
        var px = new Color32[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                px[y * w + x] = new Color32(255, 255, 255, (byte)(255f * Mathf.Clamp01(alfa((x + 0.5f) / w, (y + 0.5f) / h))));
        t.SetPixels32(px);
        t.Apply();
        _tex[clave] = t;
        return t;
    }

    private static Sprite Spr(string clave, Texture2D t, float borde = 0f)
    {
        if (_spr.TryGetValue(clave, out var s) && s != null) return s;
        s = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100f, 0,
                          SpriteMeshType.FullRect, Vector4.one * borde);
        s.hideFlags = HideFlags.HideAndDontSave;
        _spr[clave] = s;
        return s;
    }

    private static float Suavizar(float a, float b, float v)
    {
        float t = Mathf.Clamp01((v - a) / (b - a));
        return t * t * (3f - 2f * t);
    }

    private static float Radio(float u, float v) => Mathf.Sqrt((u - 0.5f) * (u - 0.5f) + (v - 0.5f) * (v - 0.5f)) * 2f;

    // Distancia (en pixeles) al borde de un rectangulo de esquinas redondas; negativa dentro
    private static float Redondeado(float u, float v, float lado, float r)
    {
        float x = Mathf.Abs(u - 0.5f) * lado - (lado * 0.5f - r), y = Mathf.Abs(v - 0.5f) * lado - (lado * 0.5f - r);
        return new Vector2(Mathf.Max(x, 0f), Mathf.Max(y, 0f)).magnitude + Mathf.Min(Mathf.Max(x, y), 0f) - r;
    }

    private static Texture2D TexFranja => Tex("Franja", 256, 1, (u, v) => Suavizar(0f, 0.38f, u) * Suavizar(0f, 0.38f, 1f - u));
    private static Texture2D TexTecla => Tex("Tecla", 32, 32, (u, v) => 0.5f - Redondeado(u, v, 32f, 5f));
    private static Texture2D TexTeclaBorde => Tex("TeclaBorde", 32, 32, (u, v) =>
        Mathf.Min(0.5f - Redondeado(u, v, 32f, 5f), Redondeado(u, v, 32f, 5f) + 2f));

    /// <summary>Banda horizontal que se desvanece por los dos lados (fondo de textos centrados).</summary>
    public static Sprite Franja => Spr("Franja", TexFranja);
    /// <summary>Banda opaca a la izquierda que se desvanece hacia la derecha.</summary>
    public static Sprite FranjaIzquierda => Spr("FranjaIzq", Tex("FranjaIzq", 256, 1, (u, v) => 1f - Suavizar(0.25f, 1f, u)));
    public static Sprite Circulo => Spr("Circulo", Tex("Circulo", 256, 256, (u, v) => (1f - Radio(u, v)) * 128f));
    public static Sprite Aro => Spr("Aro", Tex("Aro", 256, 256, (u, v) => Mathf.Min((1f - Radio(u, v)) * 128f, (Radio(u, v) - 0.97f) * 128f)));
    public static Sprite Tecla => Spr("Tecla", TexTecla, 8f);
    public static Sprite TeclaBorde => Spr("TeclaBorde", TexTeclaBorde, 8f);

    /// <summary>Punta de flecha hacia arriba, con la base hendida.</summary>
    public static Sprite Punta => Spr("Punta", Tex("Punta", 64, 64, (u, v) =>
    {
        float dx = Mathf.Abs(u - 0.5f);
        return Mathf.Min((0.95f - v) * 0.46f - dx, (v - 0.08f) - (0.42f - dx) * 0.55f) * 50f;
    }));

    /// <summary>Abanico de vision hacia arriba, que se apaga con la distancia.</summary>
    public static Sprite Cono => Spr("Cono", Tex("Cono", 128, 128, (u, v) =>
    {
        float ang = Mathf.Abs(Mathf.Atan2(u - 0.5f, v - 0.5f)) * Mathf.Rad2Deg;
        return (1f - Suavizar(30f, 36f, ang)) * Mathf.Pow(Mathf.Clamp01(1f - Radio(u, v)), 1.3f);
    }));

    /// <summary>Trozo de arco en lo alto de un circulo: de donde viene el golpe.</summary>
    public static Texture2D Arco => Tex("Arco", 512, 512, (u, v) =>
    {
        float r = Radio(u, v), ang = Mathf.Abs(Mathf.Atan2(u - 0.5f, v - 0.5f)) * Mathf.Rad2Deg;
        float a = 1f - Suavizar(4f, 26f, ang);
        float grosor = Mathf.Lerp(0.015f, 0.055f, a);      // mas grueso en el centro
        return Mathf.Clamp01((0.98f - r) * 200f) * Mathf.Clamp01((r - (0.98f - grosor)) * 200f) * a;
    });

    // ---------- OnGUI ----------

    private static readonly Dictionary<int, GUIStyle> _estilos = new Dictionary<int, GUIStyle>();
    private static GUIStyle _capa, _boton;

    /// <summary>Estilo de texto para OnGUI. Se reutiliza: no cambiarlo, pedir otro.</summary>
    public static GUIStyle Gui(int letra, TextAnchor ancla, bool titulos = true, bool partir = false)
    {
        int clave = letra * 64 + (int)ancla * 4 + (titulos ? 2 : 0) + (partir ? 1 : 0);
        if (_estilos.TryGetValue(clave, out var e) && e.font != null) return e;
        e = new GUIStyle
        {
            font = titulos ? EstiloMenu.Titulos : EstiloMenu.TextoFuente, fontSize = letra, alignment = ancla,
            richText = true, wordWrap = partir, clipping = TextClipping.Overflow
        };
        e.normal.textColor = Color.white;
        _estilos[clave] = e;
        return e;
    }

    private static readonly Regex _colores = new Regex("</?color[^>]*>", RegexOptions.Compiled);

    /// <summary>Texto con sombra. El color multiplica a los que lleve el propio texto.</summary>
    public static void Etiqueta(Rect z, string texto, GUIStyle estilo, Color color)
    {
        Color antes = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.75f * color.a);
        GUI.Label(new Rect(z.x + 1.5f, z.y + 1.5f, z.width, z.height),
                  texto.IndexOf('<') >= 0 ? _colores.Replace(texto, "") : texto, estilo);
        GUI.color = color;
        GUI.Label(z, texto, estilo);
        GUI.color = antes;
    }

    public static void Relleno(Rect z, Color color, Texture tex = null)
    {
        Color antes = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(z, tex != null ? tex : Texture2D.whiteTexture);
        GUI.color = antes;
    }

    public static void FranjaGui(Rect z, float alfa) => Relleno(z, Alfa(Fondo, alfa), TexFranja);

    /// <summary>Panel oscuro con una linea roja arriba, como los del menu.</summary>
    public static void PanelGui(Rect z)
    {
        Relleno(z, EstiloMenu.PanelFuerte);
        Relleno(new Rect(z.x, z.y, z.width, 3f), EstiloMenu.Acento);
    }

    public static float AnchoTecla(string tecla, int letra) =>
        Mathf.Max(letra * 1.75f, Gui(letra, TextAnchor.MiddleCenter).CalcSize(new GUIContent(tecla)).x + letra);

    /// <summary>Dibuja una tecla (caja redondeada con su nombre) y devuelve lo que ocupa a lo ancho.</summary>
    public static float TeclaGui(float x, float centroY, string tecla, int letra, float alfa)
    {
        float w = AnchoTecla(tecla, letra), h = letra * 1.75f;
        var z = new Rect(x, centroY - h * 0.5f, w, h);
        if (_capa == null || _capa.normal.background == null)
            _capa = new GUIStyle { border = new RectOffset(8, 8, 8, 8) };
        Color antes = GUI.color;
        _capa.normal.background = TexTecla;
        GUI.color = new Color(0.05f, 0.055f, 0.07f, 0.9f * alfa);
        GUI.Box(z, GUIContent.none, _capa);
        _capa.normal.background = TexTeclaBorde;
        GUI.color = new Color(0.93f, 0.91f, 0.88f, 0.75f * alfa);
        GUI.Box(z, GUIContent.none, _capa);
        GUI.color = Alfa(Texto, alfa);
        GUI.Label(z, tecla, Gui(letra, TextAnchor.MiddleCenter));
        GUI.color = antes;
        return w;
    }

    /// <summary>Boton para paneles de OnGUI, con el aspecto de los del menu.</summary>
    public static bool BotonGui(Rect z, string texto, bool primario)
    {
        bool encima = z.Contains(Event.current.mousePosition);
        Relleno(z, primario ? (encima ? EstiloMenu.AcentoVivo : EstiloMenu.Acento)
                            : (encima ? EstiloMenu.BotonFondoEncima : EstiloMenu.BotonFondo));
        if (_boton == null) _boton = new GUIStyle();
        bool pulsado = GUI.Button(z, GUIContent.none, _boton);
        Etiqueta(z, texto, Gui(22, TextAnchor.MiddleCenter), Texto);
        return pulsado;
    }
}
