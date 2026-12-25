using System.Collections;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

// Aspecto PROVISIONAL del juego: noche fria y humeda.
//
//   - SUPERFICIES: los shaders del mapa (ArcadeComun.hlsl) mojan el suelo, ponen
//     charcos, ensucian el pie de las paredes y les echan chorretones. Todo eso
//     depende de los valores globales "_Aspecto...": a cero se ven como antes.
//   - CIELO ABIERTO: para no mojar los interiores hace falta saber que hay techado.
//     Al empezar se tiran rayos desde arriba y se guarda en una textura la altura
//     de lo primero que tocan. Lo que queda por debajo esta a cubierto.
//   - PERSONAJES: borde de luz y colores apagados (AspectoPersonajes.cs).
//   - IMAGEN: sombras azuladas, luces calidas y grano, con un Volume propio.
//
// Se crea solo. Para quitarlo: menu Posuying > Aspecto > Desactivar.
public class AspectoVisual : MonoBehaviour
{
    private static readonly int IdLluvia = Shader.PropertyToID("_AspectoLluvia");
    private static readonly int IdZona = Shader.PropertyToID("_AspectoZona");
    private static readonly int IdRuido = Shader.PropertyToID("_AspectoRuido");
    private static readonly int IdA = Shader.PropertyToID("_AspectoA");
    private static readonly int IdB = Shader.PropertyToID("_AspectoB");

    private const float Techo = 200f, Fondo = -200f;

    /// <summary>La textura de alturas del mapa actual esta lista (la usa tambien la bruma, para saber que esta bajo techo).</summary>
    public static bool HayAlturas { get; private set; }

    private AjustesAspecto _ajustes;
    private AspectoPersonajes _personajes;
    private Texture2D _ruido, _lluvia;
    private Object _hechoPara;      // el mapa del que es la textura de alturas
    private bool _midiendo;
    private Volume _volumen;
    private ShadowsMidtonesHighlights _tonos;
    private FilmGrain _grano;
    private ColorAdjustments _color;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void CrearAlArrancar()
    {
        var ajustes = Resources.Load<AjustesAspecto>("Aspecto/AjustesAspecto");
        Shader.SetGlobalVector(IdA, Vector4.zero);
        if (ajustes == null) return;
        var go = new GameObject("Aspecto visual");
        DontDestroyOnLoad(go);
        var visual = go.AddComponent<AspectoVisual>();
        visual._ajustes = ajustes;
        visual._personajes = go.AddComponent<AspectoPersonajes>();
        visual._personajes.ajustes = ajustes;
    }

    void OnDestroy()
    {
        HayAlturas = false;
        Shader.SetGlobalVector(IdA, Vector4.zero);
        if (_volumen != null && _volumen.profile != null) Destroy(_volumen.profile);
        if (_ruido != null) Destroy(_ruido);
        if (_lluvia != null) Destroy(_lluvia);
    }

    void LateUpdate()
    {
        bool toca = _ajustes.activo && System.Array.IndexOf(_ajustes.escenas, SceneManager.GetActiveScene().name) >= 0;
        if (toca && !_midiendo) Medir();
        bool superficies = toca && _hechoPara != null;
        HayAlturas = superficies;
        // Los charcos son los pixeles del ruido por encima de este valor
        Shader.SetGlobalVector(IdA, superficies
            ? new Vector4(_ajustes.humedad, 1f - _ajustes.charcos, _ajustes.suciedad, _ajustes.chorretones) : Vector4.zero);
        Shader.SetGlobalVector(IdB, new Vector4(Plataforma.Tactil ? 0f : 1f, 0f, 0f, 0f));
        _personajes.colores = toca;
        _personajes.borde = superficies && !Bruma.EnPlato;
        Imagen(toca && !Bruma.EnPlato);     // el plato de la sala tiene su propia luz
    }

    // ---------- Imagen ----------

    private void Imagen(bool puesta)
    {
        if (_volumen == null)
        {
            if (!puesta) return;
            _volumen = gameObject.AddComponent<Volume>();
            _volumen.isGlobal = true;
            _volumen.priority = 5f;         // por encima del de la escena
            _volumen.profile = ScriptableObject.CreateInstance<VolumeProfile>();
            _tonos = _volumen.profile.Add<ShadowsMidtonesHighlights>();
            _grano = _volumen.profile.Add<FilmGrain>();
            _color = _volumen.profile.Add<ColorAdjustments>();
        }
        _volumen.enabled = puesta;
        if (!puesta) return;
        _tonos.shadows.Override(SinCambiarBrillo(_ajustes.sombras));
        _tonos.highlights.Override(SinCambiarBrillo(_ajustes.luces));
        _grano.type.Override(FilmGrainLookup.Thin1);
        _grano.intensity.Override(_ajustes.grano);
        _grano.response.Override(0.8f);
        _color.postExposure.Override(_ajustes.exposicion);
    }

    private static Vector4 SinCambiarBrillo(Color c)
    {
        float l = Mathf.Max(0.01f, c.r * 0.2126f + c.g * 0.7152f + c.b * 0.0722f);
        return new Vector4(c.r / l, c.g / l, c.b / l, 0f);
    }

    // ---------- Que esta a cielo abierto ----------

    private void Medir()
    {
        var arcade = MapaArcade.Actual;
        if (arcade != null)
        {
            if (!arcade.Listo || _hechoPara == arcade) return;
            float lado = PlanoArcade.Lado + 16f;
            StartCoroutine(Alturas(arcade, new Rect(MapaArcade.Origen.x - 8f, MapaArcade.Origen.z - 8f, lado, lado)));
            return;
        }
        if (_hechoPara != null) return;
        var suelo = GameObject.Find("Mapa_3erTercio/3er Tercio/Plane");
        var malla = suelo != null ? suelo.GetComponent<Renderer>() : null;
        if (malla == null) { enabled = false; Debug.LogWarning("[Aspecto] No encuentro el suelo del mapa"); return; }
        var b = malla.bounds;
        StartCoroutine(Alturas(malla, new Rect(b.min.x, b.min.z, b.size.x, b.size.z)));
    }

    private IEnumerator Alturas(Object para, Rect zona)
    {
        _midiendo = true;
        int lado = Plataforma.Tactil ? 512 : 1024;
        const int porFotograma = 32;
        var alturas = new NativeArray<ushort>(lado * lado, Allocator.Persistent);
        var rayos = new NativeArray<RaycastCommand>(lado * porFotograma, Allocator.Persistent);
        var toques = new NativeArray<RaycastHit>(lado * porFotograma, Allocator.Persistent);
        try
        {
            var filtro = new QueryParameters(1 << 0, false, QueryTriggerInteraction.Ignore, false);
            for (int fila = 0; fila < lado; fila += porFotograma)
            {
                for (int j = 0; j < porFotograma; j++)
                    for (int i = 0; i < lado; i++)
                        rayos[j * lado + i] = new RaycastCommand(
                            new Vector3(zona.x + (i + 0.5f) / lado * zona.width, Techo, zona.y + (fila + j + 0.5f) / lado * zona.height),
                            Vector3.down, filtro, Techo - Fondo);
                RaycastCommand.ScheduleBatch(rayos, toques, 256, 1).Complete();
                for (int k = 0; k < toques.Length; k++)
                    alturas[fila * lado + k] = Mathf.FloatToHalf(toques[k].distance > 0f ? toques[k].point.y : Fondo);
                yield return null;
            }
            if (para != null)
            {
                if (_lluvia == null)
                    _lluvia = new Texture2D(lado, lado, TextureFormat.RHalf, false, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "Alturas" };
                _lluvia.SetPixelData(alturas, 0);
                _lluvia.Apply(false);
                if (_ruido == null) _ruido = Ruido();
                Shader.SetGlobalTexture(IdLluvia, _lluvia);
                Shader.SetGlobalTexture(IdRuido, _ruido);
                Shader.SetGlobalVector(IdZona, new Vector4(zona.x, zona.y, 1f / zona.width, 1f / zona.height));
                _hechoPara = para;
            }
        }
        finally
        {
            alturas.Dispose(); rayos.Dispose(); toques.Dispose();
            _midiendo = false;
        }
    }

    // ---------- Ruido ----------
    // Se repite sin costuras. R: manchas anchas (charcos); G: detalle fino (chorretones).
    // Los valores van repartidos por igual entre 0 y 1: "mayor que 0.8" es justo el 20 %.

    private static Texture2D Ruido()
    {
        const int n = 256;
        var a = Canal(n, 5, 3); var b = Canal(n, 24, 11);
        var px = new Color32[n * n];
        for (int i = 0; i < px.Length; i++) px[i] = new Color32(a[i], b[i], 0, 255);
        var t = new Texture2D(n, n, TextureFormat.RGBA32, true, true) { wrapMode = TextureWrapMode.Repeat, name = "Ruido" };
        t.SetPixels32(px);
        t.Apply(true, true);
        return t;
    }

    private static byte[] Canal(int n, int celdas, int semilla)
    {
        var v = new float[n * n];
        float fuerza = 1f;
        for (int octava = 0; octava < 4; octava++, celdas *= 2, fuerza *= 0.5f)
        {
            var azar = new System.Random(semilla + octava);
            var puntos = new float[celdas * celdas];
            for (int i = 0; i < puntos.Length; i++) puntos[i] = (float)azar.NextDouble();
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float fx = (float)x / n * celdas, fy = (float)y / n * celdas;
                    int x0 = (int)fx, y0 = (int)fy, x1 = (x0 + 1) % celdas, y1 = (y0 + 1) % celdas;
                    float tx = Mathf.SmoothStep(0f, 1f, fx - x0), ty = Mathf.SmoothStep(0f, 1f, fy - y0);
                    v[y * n + x] += fuerza * Mathf.Lerp(Mathf.Lerp(puntos[y0 * celdas + x0], puntos[y0 * celdas + x1], tx),
                                                        Mathf.Lerp(puntos[y1 * celdas + x0], puntos[y1 * celdas + x1], tx), ty);
                }
        }
        var orden = new int[v.Length];
        for (int i = 0; i < orden.Length; i++) orden[i] = i;
        System.Array.Sort(v, orden);
        var bytes = new byte[orden.Length];
        for (int i = 0; i < orden.Length; i++) bytes[orden[i]] = (byte)(i * 255L / (orden.Length - 1));
        return bytes;
    }
}
