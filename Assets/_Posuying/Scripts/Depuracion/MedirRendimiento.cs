using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Cuanto cuesta cada efecto, en milisegundos de grafica. NO hace nada en una partida
// normal: solo si el juego se arranca con "-medir <fichero>" (junto con -autohost).
//
// Con los enemigos quietos y la camara dando vueltas, enciende y apaga cada cosa
// varias veces y compara. En el editor no sale bien (se mezcla con sus ventanas):
// hay que hacerlo en una build de desarrollo.
//   -escala <n>   escala de render, para que mande la grafica y no el procesador
//   -solo <texto> mide solo los casos que lo llevan en el nombre (p. ej. -solo bruma)
//   -fotos        guarda ademas una imagen de cada caso junto al fichero
public class MedirRendimiento : MonoBehaviour
{
    private const float Vuelta = 1.5f, Descarte = 0.25f;
    private const int Repeticiones = 2;

    private struct Caso { public string nombre; public Action<bool> poner; }

    private string _fichero;
    private float _escala = 1f;
    private bool _fotos;
    private string _solo = "";
    private readonly List<Caso> _casos = new List<Caso>();
    private readonly FrameTiming[] _tiempo = new FrameTiming[1];
    private double _gpu, _cpu;
    private int _muestras;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Arrancar()
    {
        string[] args = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(args, "-medir");
        if (i < 0 || i + 1 >= args.Length) return;
        var go = new GameObject("MedirRendimiento");
        DontDestroyOnLoad(go);
        var m = go.AddComponent<MedirRendimiento>();
        m._fichero = args[i + 1];
        m._fotos = Array.IndexOf(args, "-fotos") >= 0;
        int s = Array.IndexOf(args, "-solo");
        if (s >= 0 && s + 1 < args.Length) m._solo = args[s + 1];
        int e = Array.IndexOf(args, "-escala");
        if (e >= 0 && e + 1 < args.Length)
            float.TryParse(args[e + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out m._escala);
    }

    private void Anadir(string nombre, Action<bool> poner)
    {
        if (nombre.IndexOf(_solo, StringComparison.OrdinalIgnoreCase) >= 0) _casos.Add(new Caso { nombre = nombre, poner = poner });
    }

    private IEnumerator Start()
    {
        while (NetworkPlayer.LocalPlayer == null || !SalaEspera.EnJuego) yield return null;
        yield return new WaitForSecondsRealtime(4f);

        var jugador = NetworkPlayer.LocalPlayer.transform;
        foreach (var d in FindObjectsByType<HordeDirector>(FindObjectsSortMode.None)) d.enabled = false;
        foreach (var e in FindObjectsByType<EnemyBehaviour>(FindObjectsSortMode.None))
        {
            e.enabled = false;
            var agente = e.GetComponent<UnityEngine.AI.NavMeshAgent>();
            if (agente != null) agente.enabled = false;
        }

        var urp = (UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;
        var camara = jugador.GetComponentInChildren<Camera>();
        var datos = camara.GetUniversalAdditionalCameraData();
        Preparar(urp, camara, datos);

        Application.targetFrameRate = -1;
        QualitySettings.vSyncCount = 0;
        urp.renderScale = _escala;

        var texto = new StringBuilder();
        texto.AppendLine(SystemInfo.graphicsDeviceName + "  " + camara.scaledPixelWidth + "x" + camara.scaledPixelHeight +
                         "  enemigos=" + EnemyBehaviour.All.Count + "  bruma=" + GameSettings.FogQuality);
        texto.AppendLine("caso | con todo | cambiado | ahorro (ms de grafica) | procesador");
        for (int c = 0; c < _casos.Count; c++)
        {
            var g = new double[2]; var p = new double[2];
            for (int v = 0; v < Repeticiones * 2; v++)
            {
                int k = v % 2;
                _casos[c].poner(k == 1);
                yield return Dar(jugador);
                g[k] += _gpu / Mathf.Max(1, _muestras) / Repeticiones;
                p[k] += _cpu / Mathf.Max(1, _muestras) / Repeticiones;
                if (_fotos && v == 1)
                {
                    ScreenCapture.CaptureScreenshot(Path.ChangeExtension(_fichero, null) + "_" + c + ".png");
                    yield return null; yield return null;
                }
                _casos[c].poner(false);
            }
            texto.AppendLine(_casos[c].nombre + " | " + g[0].ToString("F2") + " | " + g[1].ToString("F2") + " | " +
                             (g[0] - g[1]).ToString("F2") + " | " + p[0].ToString("F2"));
            File.WriteAllText(_fichero, texto.ToString());
        }
        File.AppendAllText(_fichero, "FIN");
        Application.Quit();
    }

    // Una vuelta entera: cada caso ve exactamente lo mismo
    private IEnumerator Dar(Transform jugador)
    {
        _gpu = _cpu = 0; _muestras = 0;
        float inicio = Time.unscaledTime;
        Quaternion antes = jugador.rotation;
        while (Time.unscaledTime - inicio < Vuelta + Descarte)
        {
            float t = Time.unscaledTime - inicio;
            jugador.rotation = antes * Quaternion.Euler(0f, Mathf.Max(0f, t - Descarte) / Vuelta * 360f, 0f);
            FrameTimingManager.CaptureFrameTimings();
            if (t > Descarte && FrameTimingManager.GetLatestTimings(1, _tiempo) > 0 && _tiempo[0].gpuFrameTime > 0 &&
                _tiempo[0].gpuFrameTime < 1000)     // de vez en cuando Unity da un numero disparatado
            {
                _gpu += _tiempo[0].gpuFrameTime;
                _cpu += _tiempo[0].cpuMainThreadFrameTime;
                _muestras++;
            }
            yield return null;
        }
        jugador.rotation = antes;
    }

    // ---------- Lo que se compara ----------

    private void Preparar(UniversalRenderPipelineAsset urp, Camera camara, UniversalAdditionalCameraData datos)
    {
        Anadir("nada (ruido de la medida)", si => { });

        UniversalAdditionalCameraData manos = null;
        foreach (var c in datos.cameraStack) manos = c.GetUniversalAdditionalCameraData();
        if (manos != null)
        {
            Anadir("manos con el renderer completo (como antes)", si => manos.SetRenderer(si ? 0 : PlayerCameraMotion.RendererManos));
            Anadir("sin camara de manos", si => manos.GetComponent<Camera>().enabled = !si);
        }

        foreach (var f in Resources.FindObjectsOfTypeAll<ScriptableRendererFeature>())
        {
            if (!f.isActive) continue;
            var este = f;
            Anadir("sin " + f.name, si => este.SetActive(!si));
            if (f.name != "ScreenSpaceAmbientOcclusion") continue;
            var campo = f.GetType().GetField("m_Settings", BindingFlags.NonPublic | BindingFlags.Instance);
            object ajustes = campo != null ? campo.GetValue(f) : null;
            var media = ajustes != null ? ajustes.GetType().GetField("Downsample", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance) : null;
            if (media != null) Anadir("SSAO a media resolucion", si => media.SetValue(ajustes, si));
        }

        int calidad = GameSettings.FogQuality;
        Anadir("sin bruma volumetrica", si => GameSettings.FogQuality = si ? 0 : calidad);
        Anadir("bruma en Baja", si => GameSettings.FogQuality = si ? 1 : calidad);
        Anadir("bruma en Media", si => GameSettings.FogQuality = si ? 2 : calidad);
        Anadir("bruma en Alta", si => GameSettings.FogQuality = si ? 3 : calidad);

        Light luna = null;
        foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
            if (l.type == LightType.Directional && l.shadows != LightShadows.None) luna = l;
        if (luna != null) Anadir("sin sombras de la luna", si => luna.shadows = si ? LightShadows.None : LightShadows.Soft);
        Anadir("2 cascadas de sombra", si => urp.shadowCascadeCount = si ? 2 : 4);
        Anadir("sin posproceso", si =>
        {
            datos.renderPostProcessing = !si;
            if (manos != null) manos.renderPostProcessing = !si;
        });
        var bosques = FindObjectsByType<Bosque>(FindObjectsSortMode.None);
        Anadir("sin bosque ni plantas", si => { foreach (var b in bosques) b.enabled = !si; });
        Anadir("sin textura opaca", si => urp.supportsCameraOpaqueTexture = !si);

        var aspecto = Resources.Load<AjustesAspecto>("Aspecto/AjustesAspecto");
        if (aspecto != null) Anadir("sin el aspecto provisional", si => aspecto.activo = !si);
        float escala = _escala;
        Anadir("escala de render al 80 %", si => urp.renderScale = escala * (si ? 0.8f : 1f));
    }
}
