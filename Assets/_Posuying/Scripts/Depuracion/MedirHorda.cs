using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

// Cuanto cuesta la horda, con los enemigos vivos y atacando. NO hace nada en una
// partida normal: solo con "-medirhorda <fichero>" (junto con -autohost). Con
// "-arcade" se mide en un mapa generado en vez de en Historia.
//
// Primero sube el numero de enemigos y luego, con 30, apaga cosas para ver que es lo
// que pesa. Pone la grafica al 100 % alrededor de un minuto.
public class MedirHorda : MonoBehaviour
{
    private static readonly int[] Cuantos = { 0, 10, 20, 30, 50, 75 };   // 30 = tope en solitario, 75 = con cuatro
    private const float Segundos = 4f, Descarte = 0.4f;

    private string _fichero;
    private readonly FrameTiming[] _tiempo = new FrameTiming[1];
    private readonly List<float> _ms = new List<float>();
    private double _gpu, _cpu, _render;
    private int _muestras;
    private HordeDirector _horda;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Arrancar()
    {
        string[] args = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(args, "-medirhorda");
        if (i < 0 || i + 1 >= args.Length) return;
        ModoArcade.Elegido = Array.IndexOf(args, "-arcade") >= 0;
        var go = new GameObject("MedirHorda");
        DontDestroyOnLoad(go);
        go.AddComponent<MedirHorda>()._fichero = args[i + 1];
    }

    void Update()
    {
        var yo = NetworkPlayer.LocalPlayer;
        if (yo != null && yo.IsServer && yo.GetHealth() < yo.GetMaxHealth()) yo.SetHealth(yo.GetMaxHealth());
    }

    private IEnumerator Start()
    {
        while (NetworkPlayer.LocalPlayer == null || !SalaEspera.EnJuego || ModoArcade.SinMapa) yield return null;
        yield return new WaitForSecondsRealtime(4f);

        _horda = FindFirstObjectByType<HordeDirector>();
        _horda.enabled = false;
        var especiales = FindFirstObjectByType<DirectorEspeciales>();
        if (especiales != null) especiales.activo = false;
        foreach (var e in FindObjectsByType<EnemyBehaviour>(FindObjectsSortMode.None)) Destroy(e.gameObject);
        Application.targetFrameRate = -1;
        QualitySettings.vSyncCount = 0;
        yield return new WaitForSecondsRealtime(1f);

        var texto = new StringBuilder();
        texto.AppendLine((ModoArcade.Activo ? "ARCADE " : "HISTORIA ") + SystemInfo.graphicsDeviceName + " / " + SystemInfo.processorType + "  " + Screen.width + "x" + Screen.height);
        texto.AppendLine("enemigos | fps medio | peor 1 % (fps) | grafica ms | procesador ms | hilo de dibujo ms");
        int hay = 0;
        foreach (int n in Cuantos)
        {
            for (; hay < n; hay++) { Crear(); if (hay % 3 == 0) yield return null; }
            yield return new WaitForSecondsRealtime(n == 0 ? 0.5f : 3f);   // que lleguen y rodeen
            yield return Medir(Segundos);
            texto.AppendLine(EnemyBehaviour.All.Count + Linea());
            File.WriteAllText(_fichero, texto.ToString());
            if (n == 30)
            {
                ScreenCapture.CaptureScreenshot(Path.ChangeExtension(_fichero, null) + "_30.png");
                yield return null; yield return null;
                yield return Comparar(texto);
            }
        }
        File.AppendAllText(_fichero, "FIN");
        Application.Quit();
    }

    private void Crear()
    {
        Vector3 centro = NetworkPlayer.LocalPlayer.transform.position;
        for (int k = 0; k < 30; k++)
        {
            Vector2 d = UnityEngine.Random.insideUnitCircle.normalized * UnityEngine.Random.Range(5f, 14f);
            if (!NavMesh.SamplePosition(centro + new Vector3(d.x, 0f, d.y), out NavMeshHit h, 3f, NavMesh.AllAreas)) continue;
            int tipos = _horda.commonPrefabs.Length + _horda.specialPrefabs.Length;
            _horda.RestoreEnemy(UnityEngine.Random.Range(0, tipos), h.position + Vector3.up, 0f, 100000f, 100000f);
            return;
        }
    }

    private IEnumerator Comparar(StringBuilder texto)
    {
        var enemigos = new List<EnemyBehaviour>(EnemyBehaviour.All);
        var dibujos = new List<Renderer>();
        var animadores = new List<Animator>();
        foreach (var e in enemigos) { dibujos.AddRange(e.GetComponentsInChildren<Renderer>()); animadores.AddRange(e.GetComponentsInChildren<Animator>()); }
        dibujos.RemoveAll(r => !r.enabled);
        var casos = new List<KeyValuePair<string, Action<bool>>>
        {
            new KeyValuePair<string, Action<bool>>("sin sombras de enemigos", si => { foreach (var r in dibujos) r.shadowCastingMode = si ? ShadowCastingMode.Off : ShadowCastingMode.On; }),
            new KeyValuePair<string, Action<bool>>("enemigos sin dibujar", si => { foreach (var r in dibujos) r.enabled = !si; }),
            new KeyValuePair<string, Action<bool>>("sin animacion", si => { foreach (var a in animadores) a.enabled = !si; }),
            new KeyValuePair<string, Action<bool>>("sin IA (quietos)", si => { foreach (var e in enemigos) { e.enabled = !si; var a = e.GetComponent<NavMeshAgent>(); if (a != null && a.isOnNavMesh) a.isStopped = si; } })
        };
        foreach (var c in casos)
        {
            var g = new double[2]; var p = new double[2]; var d = new double[2];
            for (int v = 0; v < 4; v++)
            {
                c.Value(v % 2 == 1);
                yield return Medir(1.6f);
                int m = Mathf.Max(1, _muestras);
                g[v % 2] += _gpu / m / 2; p[v % 2] += _cpu / m / 2; d[v % 2] += _render / m / 2;
            }
            c.Value(false);
            texto.AppendLine("   con 30, " + c.Key + ": ahorra grafica " + (g[0] - g[1]).ToString("F2") + ", procesador " + (p[0] - p[1]).ToString("F2") + ", dibujo " + (d[0] - d[1]).ToString("F2"));
        }
    }

    // Dando vueltas sobre si mismo, para ver enemigos por todos lados
    private IEnumerator Medir(float segundos)
    {
        _gpu = _cpu = _render = 0; _muestras = 0; _ms.Clear();
        var yo = NetworkPlayer.LocalPlayer.transform;
        Quaternion antes = yo.rotation;
        float inicio = Time.unscaledTime;
        while (Time.unscaledTime - inicio < segundos + Descarte)
        {
            float t = Time.unscaledTime - inicio;
            yo.rotation = antes * Quaternion.Euler(0f, Mathf.Max(0f, t - Descarte) / segundos * 360f, 0f);
            FrameTimingManager.CaptureFrameTimings();
            if (t > Descarte)
            {
                _ms.Add(Time.unscaledDeltaTime * 1000f);
                if (FrameTimingManager.GetLatestTimings(1, _tiempo) > 0 && _tiempo[0].gpuFrameTime > 0 && _tiempo[0].gpuFrameTime < 1000)   // a veces el controlador da un disparate
                {
                    _gpu += _tiempo[0].gpuFrameTime;
                    _cpu += _tiempo[0].cpuMainThreadFrameTime;
                    _render += _tiempo[0].cpuRenderThreadFrameTime;
                    _muestras++;
                }
            }
            yield return null;
        }
        yo.rotation = antes;
    }

    private string Linea()
    {
        float suma = 0f;
        foreach (float x in _ms) suma += x;
        _ms.Sort();
        float peor = _ms[Mathf.Min(_ms.Count - 1, Mathf.FloorToInt(_ms.Count * 0.99f))];
        int m = Mathf.Max(1, _muestras);
        return " | " + (1000f * _ms.Count / suma).ToString("F0") + " | " + (1000f / peor).ToString("F0") + " | " + (_gpu / m).ToString("F2") +
               " | " + (_cpu / m).ToString("F2") + " | " + (_render / m).ToString("F2");
    }
}
