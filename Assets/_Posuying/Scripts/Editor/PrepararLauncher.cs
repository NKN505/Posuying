using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

// Deja lista una version de Windows para publicarla (menu Posuying > Launcher > Preparar
// version): hace la build, compila el launcher y lo reparte todo en los archivos que hay que
// subir a GitHub.
//
// NO sube nada: abre la carpeta y la pagina de GitHub donde soltarlos. El reparto lo hace
// Launcher/Publicador. Guia: Docs/09-launcher.md
//
// Hace falta el SDK de .NET (https://dotnet.microsoft.com/download), que no viene con Unity.
public class PrepararLauncher : EditorWindow
{
    private string _version;
    private string _novedades = "";

    [MenuItem("Posuying/Launcher/Preparar versión")]
    private static void Abrir()
    {
        var v = GetWindow<PrepararLauncher>(true, "Preparar versión para el launcher");
        v.minSize = new Vector2(460f, 330f);
        v._version = Siguiente(PlayerSettings.bundleVersion);
    }

    // 0.2.0 -> 0.2.1
    private static string Siguiente(string v)
    {
        var m = Regex.Match(v, @"^(\d+)\.(\d+)(?:\.(\d+))?$");
        return m.Success ? m.Groups[1].Value + "." + m.Groups[2].Value + "." + (m.Groups[3].Success ? int.Parse(m.Groups[3].Value) + 1 : 1) : v;
    }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("La de ahora es la " + PlayerSettings.bundleVersion);
        _version = EditorGUILayout.TextField("Versión nueva", _version);
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Novedades (una por línea; se leen en el launcher)");
        _novedades = EditorGUILayout.TextArea(_novedades, GUILayout.Height(140f));
        EditorGUILayout.HelpBox("Tarda unos minutos y no sube nada: al terminar se abren la carpeta y la página de GitHub.", MessageType.Info);
        using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling))
            if (GUILayout.Button("PREPARAR", GUILayout.Height(32f)))
            {
                string version = _version.Trim(), novedades = _novedades;
                Close();
                // Al siguiente paso del editor, con esta ventana ya cerrada. No vale delayCall:
                // si se cambia a otro programa, espera a que se vuelva a Unity
                EditorApplication.CallbackFunction luego = null;
                luego = () =>
                {
                    EditorApplication.update -= luego;
                    string error = Preparar(version, novedades, out string salida);
                    if (error != null) { EditorUtility.DisplayDialog("Launcher", error, "Vale"); return; }
                    EditorUtility.RevealInFinder(Path.Combine(salida, "version.json"));
                    Application.OpenURL("https://github.com/NKN505/Posuying/releases/new?tag=v" + version + "&title=" + Uri.EscapeDataString("Posuying " + version) + "&body=" + Uri.EscapeDataString(novedades));
                    EditorUtility.DisplayDialog("Launcher", "Versión " + version + " lista en " + salida +
                        "\n\nEn la página de GitHub que se ha abierto: arrastra TODOS los archivos de esa carpeta y pulsa «Publish release».", "Vale");
                };
                EditorApplication.update += luego;
            }
    }

    /// <summary>Devuelve null si ha ido bien, o que ha fallado. "extra" son opciones del Publicador.</summary>
    public static string Preparar(string version, string novedades, out string salida, string extra = "")
    {
        string proyecto = Directory.GetParent(Application.dataPath).FullName;
        string obra = Path.Combine(proyecto, "Builds", "Launcher"), juego = Path.Combine(obra, "Juego");
        salida = Path.Combine(obra, "v" + version);
        if (!Regex.IsMatch(version, @"^\d+\.\d+(\.\d+)?$")) return "La versión tiene que ser como 0.3.0.";
        if (Directory.Exists(salida) && Directory.GetFileSystemEntries(salida).Length > 0) return "Ya hay una versión " + version + " preparada en " + salida + ". Borra esa carpeta para repetirla.";
        string dotnet = BuscarDotnet();
        if (dotnet == null) return "Falta el SDK de .NET, que compila el launcher.\nInstálalo desde https://dotnet.microsoft.com/download y repite.";

        string antes = PlayerSettings.bundleVersion;
        bool bien = false;
        try
        {
            // Primero lo rapido, que es lo que avisa antes de los minutos de build
            string launcher = Path.Combine(proyecto, "Launcher");
            Barra("Compilando el launcher", 0.05f);
            string error = Ejecutar(dotnet, "build PosuyingLauncher.csproj -c Release -v q -nologo", launcher)
                        ?? Ejecutar(dotnet, "build Publicador/Publicador.csproj -c Release -v q -nologo", launcher);
            if (error != null) return "El launcher no compila:\n" + error;

            Barra("Haciendo la build de Windows", 0.15f);
            PlayerSettings.bundleVersion = version;
            if (Directory.Exists(juego)) Directory.Delete(juego, true);   // que no se cuelen restos de otra
            string r = Multiplataforma.Compilar("Windows", false, juego);
            if (!File.Exists(Path.Combine(juego, "Posuying.exe")) || r.Contains("FALLADO")) return r;

            Barra("Repartiendo en paquetes", 0.8f);
            string texto = Path.Combine(obra, "novedades.txt");
            File.WriteAllText(texto, novedades, new UTF8Encoding(false));
            error = Ejecutar(Path.Combine(launcher, "Publicador", "bin", "Release", "net48", "Publicador.exe"),
                "-juego \"" + juego + "\" -launcher \"" + Path.Combine(launcher, "bin", "Release", "net48", "PosuyingLauncher.exe") +
                "\" -version " + version + " -novedades \"" + texto + "\" -salida \"" + salida + "\" " + extra, obra);
            if (error != null) return error;
            bien = true;
            return null;
        }
        finally
        {
            if (!bien) PlayerSettings.bundleVersion = antes;
            AssetDatabase.SaveAssets();
            EditorUtility.ClearProgressBar();
        }
    }

    private static void Barra(string que, float k) => EditorUtility.DisplayProgressBar("Preparar versión", que, k);

    private static string BuscarDotnet()
    {
        string casa = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var sitios = new System.Collections.Generic.List<string> { Path.Combine(casa, ".dotnet") };
        sitios.AddRange((Environment.GetEnvironmentVariable("PATH") ?? "").Split(';'));
        sitios.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "dotnet"));
        foreach (string s in sitios)
        {
            string d = s.Trim().Trim('"');
            // Con solo el "runtime" hay dotnet.exe, pero no puede compilar
            if (d != "" && File.Exists(Path.Combine(d, "dotnet.exe")) && Directory.Exists(Path.Combine(d, "sdk"))) return Path.Combine(d, "dotnet.exe");
        }
        return null;
    }

    // Null si ha ido bien, o lo que ha dicho el programa
    private static string Ejecutar(string programa, string argumentos, string carpeta)
    {
        var i = new ProcessStartInfo(programa, argumentos)
        {
            WorkingDirectory = carpeta, UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8,
        };
        var texto = new StringBuilder();
        using (var p = new Process { StartInfo = i })
        {
            p.OutputDataReceived += (s, e) => { if (e.Data != null) lock (texto) texto.AppendLine(e.Data); };
            p.ErrorDataReceived += (s, e) => { if (e.Data != null) lock (texto) texto.AppendLine(e.Data); };
            p.Start();
            p.BeginOutputReadLine();
            p.BeginErrorReadLine();
            p.WaitForExit();
            UnityEngine.Debug.Log("[Launcher] " + Path.GetFileName(programa) + "\n" + texto);
            return p.ExitCode == 0 ? null : texto.ToString();
        }
    }
}
