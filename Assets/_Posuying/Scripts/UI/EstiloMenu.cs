using UnityEngine;

// Identidad visual de los menus: colores, tipografias y texturas generadas.
// Todo el menu se construye por codigo, asi que cambiar el aspecto es cambiar esto.
//
// Tipografias (licencia OFL, ver Resources/Fuentes): Oswald para titulos, rotulos y
// navegacion; Liberation Sans para el texto corrido.
public static class EstiloMenu
{
    // ---------- Colores ----------
    // Paleta fria y apagada (la bruma) con un unico acento rojo sangre.

    public static readonly Color Texto = new Color(0.93f, 0.91f, 0.88f, 1f);        // blanco roto, calido
    public static readonly Color TextoSuave = new Color(0.93f, 0.91f, 0.88f, 0.58f);
    public static readonly Color TextoTenue = new Color(0.93f, 0.91f, 0.88f, 0.34f);
    public static readonly Color Acento = new Color(0.64f, 0.15f, 0.11f, 1f);       // #A3271C
    public static readonly Color AcentoVivo = new Color(0.86f, 0.27f, 0.21f, 1f);
    public static readonly Color AcentoTexto = new Color(0.91f, 0.41f, 0.36f, 1f);  // #E8695C, para leer sobre oscuro
    public static readonly Color Panel = new Color(0.03f, 0.035f, 0.05f, 0.84f);
    public static readonly Color PanelFuerte = new Color(0.02f, 0.025f, 0.035f, 0.94f);
    // Grises casi opacos y no blanco translucido: el proyecto trabaja en espacio de color
    // lineal y ahi un blanco al 3% ya se ve como un gris claro sobre el panel
    public static readonly Color Linea = new Color(0.2f, 0.21f, 0.24f, 1f);
    public static readonly Color LineaCampo = new Color(0.32f, 0.33f, 0.37f, 1f);
    public static readonly Color Campo = new Color(0.075f, 0.08f, 0.095f, 0.95f);
    public static readonly Color BotonFondo = new Color(0.11f, 0.115f, 0.13f, 0.95f);
    public static readonly Color BotonFondoEncima = new Color(0.19f, 0.195f, 0.21f, 0.97f);
    public static readonly Color PeligroEncima = new Color(0.32f, 0.09f, 0.08f, 0.96f);
    public static readonly Color Ok = new Color(0.47f, 0.74f, 0.52f, 1f);
    public static readonly Color Aviso = new Color(0.95f, 0.72f, 0.45f, 1f);
    public static readonly Color Error = new Color(0.95f, 0.5f, 0.45f, 1f);

    // ---------- Tipografias ----------

    private static Font _titulos, _texto;

    public static Font Titulos
    {
        get
        {
            if (_titulos == null) _titulos = Resources.Load<Font>("Fuentes/Oswald-Bold");
            return _titulos != null ? _titulos : Texto_;
        }
    }

    public static Font TextoFuente => Texto_;

    private static Font Texto_
    {
        get
        {
            if (_texto == null) _texto = Resources.Load<Font>("Fuentes/LiberationSans");
            if (_texto == null) _texto = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            return _texto;
        }
    }

    /// <summary>Separa las letras con espacios: para el logotipo, que va muy espaciado.</summary>
    public static string Espaciado(string s)
    {
        var sb = new System.Text.StringBuilder(s.Length * 2);
        for (int i = 0; i < s.Length; i++)
        {
            if (i > 0) sb.Append(' ');
            sb.Append(s[i]);
        }
        return sb.ToString();
    }

    // ---------- Texturas generadas (sin archivos de imagen) ----------

    private static Texture2D _vineta, _degradadoIzquierda;

    /// <summary>Vineta: transparente en el centro y oscura en los bordes.</summary>
    public static Texture2D Vineta
    {
        get
        {
            if (_vineta != null) return _vineta;
            const int n = 128;
            _vineta = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Vineta" };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx * 0.8f + dy * dy);
                    // OJO: Mathf.SmoothStep(a, b, t) no es el smoothstep de los shaders (interpola
                    // entre a y b): con el se salia de rango y pintaba una mancha invertida
                    float t = Mathf.Clamp01((d - 0.55f) / (1.4f - 0.55f));
                    float a = t * t * (3f - 2f * t);
                    px[y * n + x] = new Color32(0, 0, 0, (byte)(a * 200f));
                }
            _vineta.SetPixels32(px);
            _vineta.Apply();
            return _vineta;
        }
    }

    /// <summary>Degradado horizontal: oscuro a la izquierda (donde va el menu) y nada a la derecha.</summary>
    public static Texture2D DegradadoIzquierda
    {
        get
        {
            if (_degradadoIzquierda != null) return _degradadoIzquierda;
            const int n = 256;
            _degradadoIzquierda = new Texture2D(n, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "DegradadoIzquierda" };
            var px = new Color32[n];
            for (int x = 0; x < n; x++)
            {
                float t = x / (n - 1f);
                float a = Mathf.Pow(1f - Mathf.Clamp01(t / 0.62f), 1.6f);
                px[x] = new Color32(4, 5, 8, (byte)(a * 215f));
            }
            _degradadoIzquierda.SetPixels32(px);
            _degradadoIzquierda.Apply();
            return _degradadoIzquierda;
        }
    }

    private static Texture2D _grano;

    /// <summary>
    /// Grano de pelicula muy fino: motas que solo oscurecen (negro con transparencia al
    /// azar), un texel por pixel. No aclara los negros, que en espacio lineal se notaba mucho.
    /// </summary>
    public static Texture2D Grano
    {
        get
        {
            if (_grano != null) return _grano;
            const int n = 512;
            _grano = new Texture2D(n, n, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, name = "Grano"
            };
            var px = new Color32[n * n];
            var rnd = new System.Random(1337);
            for (int i = 0; i < px.Length; i++)
            {
                byte a = (byte)rnd.Next(0, 256);
                px[i] = new Color32(0, 0, 0, a);
            }
            _grano.SetPixels32(px);
            _grano.Apply();
            return _grano;
        }
    }

    // ---------- Animacion ----------

    /// <summary>Suavizado "sale rapido y frena" (para entradas y deslizamientos).</summary>
    public static float Frenada(float t)
    {
        t = Mathf.Clamp01(t);
        return 1f - Mathf.Pow(1f - t, 3f);
    }
}
