using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.AI;

// Fotos de la bruma, siempre desde los mismos sitios, para comparar un antes y un
// despues. NO hace nada en una partida normal: solo con "-fotosbruma <carpeta>".
//
//   Posuying.exe -fotosbruma C:\fotos            menu, sala y partida de Historia (~1 min)
//   Posuying.exe -fotosbruma C:\fotos -arcade    lo mismo en un mapa generado (siempre el
//                                                mismo) y una foto de cada parcela
//
// OJO: la bruma hay que juzgarla EN UNA BUILD. En el editor se veia bien mientras en la
// build no llegaba a los objetos (ver Docs/07-trampas.md).
public class FotosBruma : MonoBehaviour
{
    private const BindingFlags Privado = BindingFlags.NonPublic | BindingFlags.Instance;

    private struct Sitio
    {
        public string nombre; public Vector3 pies; public float rumbo;
        public Sitio(string n, float x, float y, float z, float r) { nombre = n; pies = new Vector3(x, y, z); rumbo = r; }
    }

    // La luna sale hacia +Z (rumbo 0): hay fotos de cara a ella y de espaldas
    private static readonly Sitio[] Historia =
    {
        new Sitio("calle", -25.5f, 0f, 34.5f, 180f),
        new Sitio("calle_luna", -25.5f, 0f, 12f, 0f),
        new Sitio("cementerio", -112f, 0f, -46.6f, 41f),
        new Sitio("callejon", -11.5f, 0f, 57f, 183f),
        new Sitio("barricada", -111.9f, 0f, 94.4f, 131f),
        new Sitio("cruz", -92.8f, 0f, 4.2f, 229f),
    };

    private const int SemillaArcade = 2512;

    private string _carpeta;
    private readonly List<EnemyBehaviour> _enemigos = new List<EnemyBehaviour>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Arrancar()
    {
        string[] args = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(args, "-fotosbruma");
        if (i < 0 || i + 1 >= args.Length) return;
        ModoArcade.Elegido = Array.IndexOf(args, "-arcade") >= 0;
        Empezar(args[i + 1]);
    }

    /// <summary>Tambien se puede llamar en el editor, ya en Play y en el menu.</summary>
    public static void Empezar(string carpeta)
    {
        Directory.CreateDirectory(carpeta);
        var go = new GameObject("FotosBruma");
        DontDestroyOnLoad(go);
        go.AddComponent<FotosBruma>()._carpeta = carpeta;
        Application.runInBackground = true;
    }

    private static WaitForSecondsRealtime Pausa(float s) => new WaitForSecondsRealtime(s);

    private IEnumerator Foto(string nombre)
    {
        ScreenCapture.CaptureScreenshot(Path.Combine(_carpeta, nombre + ".png"));
        yield return null;
        yield return null;
    }

    private IEnumerator Start()
    {
        yield return Pausa(4f);
        yield return Menu();
        yield return Sala();
        yield return Partida();
        File.WriteAllText(Path.Combine(_carpeta, "fin.txt"), "FIN");
        Application.Quit();
    }

    // Los planos del fondo del menu, cada uno a la mitad de su recorrido
    private IEnumerator Menu()
    {
        var fondo = FindFirstObjectByType<FondoMenu>();
        if (fondo == null) yield break;
        var plano = typeof(FondoMenu).GetField("_plano", Privado);
        var t = typeof(FondoMenu).GetField("_t", Privado);
        for (int i = 0; i < 5; i++)
        {
            plano.SetValue(fondo, i);
            t.SetValue(fondo, 6f);
            yield return Pausa(0.7f);
            yield return Foto("menu_" + (i + 1));
        }
    }

    private IEnumerator Sala()
    {
        var nm = NetworkManager.Singleton;
        var transporte = nm.GetComponent<UnityTransport>();
        if (transporte != null) transporte.SetConnectionData("127.0.0.1", 7777);
        var arcade = FindFirstObjectByType<ModoArcade>();
        if (arcade != null) arcade.semillaFija = SemillaArcade;   // antes de empezar: el mapa se elige al abrir la sala
        nm.StartHost();
        while (NetworkPlayer.LocalPlayer == null || SalaEspera.Instance == null) yield return null;
        yield return Pausa(5f);
        yield return Foto("sala");
        SalaEspera.Instance.EmpezarAhora();
        while (!SalaEspera.EnJuego || ModoArcade.SinMapa) yield return null;
        yield return Pausa(3f);
    }

    private IEnumerator Partida()
    {
        var horda = FindFirstObjectByType<HordeDirector>();
        horda.enabled = false;
        var especiales = FindFirstObjectByType<DirectorEspeciales>();
        if (especiales != null) especiales.activo = false;
        foreach (var e in FindObjectsByType<EnemyBehaviour>(FindObjectsSortMode.None)) Destroy(e.gameObject);

        var yo = NetworkPlayer.LocalPlayer;
        var sitios = new List<Sitio>();
        if (ModoArcade.Activo)
        {
            Vector3 p = yo.transform.position;
            for (int k = 0; k < 4; k++) sitios.Add(new Sitio("arcade_" + k * 90, p.x, p.y, p.z, k * 90f));
        }
        else sitios.AddRange(Historia);

        // Tres enemigos quietos, cada vez mas lejos: para ver como se los come la bruma
        for (int i = 0; i < 3; i++)
        {
            var e = horda.RestoreEnemy(i, yo.transform.position + Vector3.up, 0f, 100000f, 100000f);
            if (e == null) continue;
            e.enabled = false;
            var agente = e.GetComponent<NavMeshAgent>();
            if (agente != null) agente.enabled = false;
            _enemigos.Add(e);
        }

        foreach (var s in sitios)
        {
            Colocar(yo, s);
            Linterna(false);
            yield return Pausa(1.2f);
            yield return Foto("juego_" + s.nombre);
            Linterna(true);
            yield return Pausa(0.5f);
            yield return Foto("juego_" + s.nombre + "_linterna");
        }
        if (ModoArcade.Activo) yield return Parcelas(yo);

        // El primer sitio con cada calidad de bruma
        int calidad = GameSettings.FogQuality;
        Colocar(yo, sitios[0]);
        Linterna(true);
        for (int c = 0; c <= 3; c++)
        {
            GameSettings.FogQuality = c;
            yield return Pausa(c == 0 ? 1.2f : 0.5f);
            yield return Foto("calidad_" + c);
        }
        GameSettings.FogQuality = calidad;
    }

    // Cada parcela desde su sitio libre mas alejado, mirando al centro: para ver los edificios
    private IEnumerator Parcelas(PlayerController yo)
    {
        var mapa = MapaArcade.Actual;
        foreach (var solar in mapa.Plano.solares)
        {
            if (solar.bloque == null) continue;
            Vector3 centro = mapa.AEscena(solar.Centro), desde = centro;
            float lejos = -1f;
            foreach (var libre in solar.bloque.libres)
            {
                Vector3 p = mapa.AEscena(solar.AMapa(libre));
                float d = Vector3.Distance(p, centro);
                if (d <= lejos || Physics.Raycast(p + Vector3.up * 1.6f, centro - p, 4f)) continue;   // sin una pared en las narices
                lejos = d; desde = p;
            }
            Vector3 hacia = centro - desde;
            yo.TeleportarA(Suelo(desde) + Vector3.up * 0.1f, Mathf.Atan2(hacia.x, hacia.z) * Mathf.Rad2Deg);
            yield return Pausa(1f);
            yield return Foto("parcela_" + solar.bloque.name.Replace("Bloque_", "") + "_" + solar.i + solar.j);
        }
    }

    private void Colocar(PlayerController yo, Sitio s)
    {
        Vector3 pies = Suelo(s.pies);
        yo.TeleportarA(pies + Vector3.up * 0.1f, s.rumbo);
        Vector3 frente = Quaternion.Euler(0f, s.rumbo, 0f) * Vector3.forward, lado = Vector3.Cross(Vector3.up, frente);
        for (int i = 0; i < _enemigos.Count; i++)
        {
            Vector3 donde = Suelo(pies + frente * (6f + i * 6.5f) + lado * (i == 1 ? -1.6f : i == 2 ? 1.2f : 0.4f)) + Vector3.up;
            _enemigos[i].transform.SetPositionAndRotation(donde, Quaternion.Euler(0f, s.rumbo + 180f, 0f));   // el centro del enemigo va a 1 m del suelo
        }
    }

    private static Vector3 Suelo(Vector3 p) =>
        NavMesh.SamplePosition(p, out NavMeshHit h, 4f, NavMesh.AllAreas) ? h.position : p;

    private static void Linterna(bool si)
    {
        var f = NetworkPlayer.LocalPlayer.GetComponentInChildren<Flashlight>();
        if (f != null) ((NetworkVariable<bool>)typeof(Flashlight).GetField("netIsOn", Privado).GetValue(f)).Value = si;
    }
}
