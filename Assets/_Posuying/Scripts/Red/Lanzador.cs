using System;
using System.IO;
using System.Text;
using UnityEngine;

// Enlace del juego con su launcher de Windows: recoge la cuenta con la que se ha entrado alli.
// El launcher es un programa aparte (carpeta Launcher/, guia en Docs/09-launcher.md).
//
// Abierto desde el launcher, el jugador ya ha entrado alli en su cuenta: el juego usa esa
// misma sesion y en el menu no sale la pestana CUENTA. El launcher se la pasa por variables
// de entorno (ver Juego.cs en Launcher/Nucleo).
//
// Si alguien abre directamente el .exe de un juego instalado por el launcher, se abre el
// launcher en su lugar, para que no se quede sin actualizar. Con -sinlauncher, no.
//
// Una copia sin launcher (la de un companero, una de desarrollo) y las demas plataformas
// (web, Android, Linux, Mac) funcionan como siempre.
public static class Lanzador
{
    /// <summary>El juego se ha abierto desde el launcher: la cuenta y la licencia se llevan alli.</summary>
    public static bool Presente { get; private set; }

    [Serializable] private class Sesion { public string acceso = "", sesion = ""; }
    [Serializable] private class Ficha { public string launcher = ""; }

    private static Sesion _sesion;

    /// <summary>La sesion que ha pasado el launcher. Solo la da una vez.</summary>
    public static bool TomarSesion(out string acceso, out string sesion)
    {
        acceso = _sesion?.acceso;
        sesion = _sesion?.sesion;
        _sesion = null;
        return !string.IsNullOrEmpty(acceso) && !string.IsNullOrEmpty(sesion);
    }

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Arrancar()
    {
        Presente = !string.IsNullOrEmpty(Tomar("POSUYING_LAUNCHER"));
        string datos = Tomar("POSUYING_SESION");
        if (Presente)
        {
            // OJO: no escribir nunca la sesion en el registro
            try { if (!string.IsNullOrEmpty(datos)) _sesion = JsonUtility.FromJson<Sesion>(Encoding.UTF8.GetString(Convert.FromBase64String(datos))); }
            catch (Exception) { Debug.LogWarning("[Lanzador] La sesion del launcher no se entiende."); }
            Debug.Log("[Lanzador] Abierto desde el launcher" + (_sesion != null ? ", con sesion." : "."));
            return;
        }
        if (!Debug.isDebugBuild && Array.IndexOf(Environment.GetCommandLineArgs(), "-sinlauncher") < 0) AbrirLauncher();
    }

    // Se borran al leerlas: que no las herede ningun programa que abra el juego
    private static string Tomar(string nombre)
    {
        string v = Environment.GetEnvironmentVariable(nombre);
        if (v != null) Environment.SetEnvironmentVariable(nombre, null);
        return v;
    }

    private static void AbrirLauncher()
    {
        try
        {
            string ficha = Path.Combine(Path.GetDirectoryName(Application.dataPath), "_launcher", "instalado.json");
            if (!File.Exists(ficha)) return;
            string exe = JsonUtility.FromJson<Ficha>(File.ReadAllText(ficha)).launcher;
            if (Path.GetFileName(exe) != "PosuyingLauncher.exe" || !File.Exists(exe)) return;
            Debug.Log("[Lanzador] Instalado con el launcher: se abre el launcher.");
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(exe) });
            Application.Quit();
        }
        catch (Exception e) { Debug.LogWarning("[Lanzador] No se pudo abrir el launcher: " + e.Message); }
    }
#endif
}
