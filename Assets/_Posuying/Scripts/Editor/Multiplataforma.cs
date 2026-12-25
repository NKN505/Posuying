using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Player;
using UnityEngine;

// Posuying > Multiplataforma
//
// Herramientas para sacar el juego en todas las plataformas desde este PC:
//
//   - COMPROBAR: compila los scripts como si fueran para esa plataforma, SIN
//     cambiar la plataforma activa del editor (cambiarla tarda varios minutos).
//     Sirve para pillar codigo que solo existe en Windows antes de ponerse a
//     hacer una build.
//   - COMPILAR: hace la build en Builds/<Plataforma>/.
//
// Para compilar para una plataforma hace falta su modulo en Unity Hub
// (Installs > tu version > Add modules). Si falta, el menu lo dice.
public static class Multiplataforma
{
    public struct Destino
    {
        public string nombre;
        public BuildTarget objetivo;
        public BuildTargetGroup grupo;
        public string archivo;   // dentro de Builds/<nombre>/
    }

    public static readonly Destino[] Destinos =
    {
        new Destino { nombre = "Windows", objetivo = BuildTarget.StandaloneWindows64, grupo = BuildTargetGroup.Standalone, archivo = "Posuying.exe" },
        new Destino { nombre = "Linux",   objetivo = BuildTarget.StandaloneLinux64,   grupo = BuildTargetGroup.Standalone, archivo = "Posuying.x86_64" },
        new Destino { nombre = "Mac",     objetivo = BuildTarget.StandaloneOSX,       grupo = BuildTargetGroup.Standalone, archivo = "Posuying.app" },
        new Destino { nombre = "Android", objetivo = BuildTarget.Android,             grupo = BuildTargetGroup.Android,    archivo = "Posuying.apk" },
        new Destino { nombre = "Web",     objetivo = BuildTarget.WebGL,               grupo = BuildTargetGroup.WebGL,      archivo = "" },
    };

    public static Destino Buscar(string nombre) => Destinos.First(d => d.nombre == nombre);

    /// <summary>El modulo de esa plataforma esta instalado en este Unity.</summary>
    public static bool Instalado(Destino d) => BuildPipeline.IsBuildTargetSupported(d.grupo, d.objetivo);

    // ---------- Comprobar ----------

    [MenuItem("Posuying/Multiplataforma/Comprobar que compila en todas")]
    private static void ComprobarTodas()
    {
        var informe = new List<string>();
        foreach (var d in Destinos) informe.Add(Comprobar(d.nombre));
        string texto = string.Join("\n\n", informe);
        Debug.Log("[Multiplataforma]\n" + texto);
        EditorUtility.DisplayDialog("Multiplataforma", Resumen(texto), "Vale");
    }

    /// <summary>
    /// Compila los scripts del juego para esa plataforma y devuelve un informe
    /// (errores incluidos). No cambia la plataforma activa.
    /// </summary>
    public static string Comprobar(string nombre)
    {
        var d = Buscar(nombre);
        if (!Instalado(d)) return nombre + ": FALTA EL MODULO (instalalo en Unity Hub)";

        var errores = new List<string>();
        Application.LogCallback recoger = (mensaje, pila, tipo) =>
        {
            // "TypeDB" son avisos internos de Unity al compilar para la plataforma activa, no errores del juego
            if ((tipo == LogType.Error || tipo == LogType.Exception) && !mensaje.StartsWith("TypeDB"))
                errores.Add(mensaje.Split('\n')[0]);
        };

        string carpeta = Path.Combine(Path.GetTempPath(), "PosuyingComprobar_" + nombre);
        Application.logMessageReceived += recoger;
        ScriptCompilationResult resultado;
        try
        {
            resultado = PlayerBuildInterface.CompilePlayerScripts(
                new ScriptCompilationSettings { target = d.objetivo, group = d.grupo }, carpeta);
        }
        finally
        {
            Application.logMessageReceived -= recoger;
        }

        int ensamblados = resultado.assemblies != null ? resultado.assemblies.Count : 0;
        var distintos = errores.Distinct().ToList();
        if (distintos.Count == 0) return nombre + ": OK (" + ensamblados + " ensamblados)";

        return nombre + ": " + distintos.Count + " ERRORES\n  " + string.Join("\n  ", distintos.Take(30)) +
               (distintos.Count > 30 ? "\n  ..." : "");
    }

    private static string Resumen(string texto) =>
        string.Join("\n", texto.Split('\n').Where(l => !l.StartsWith("  ")));

    // ---------- Ajustes de cada plataforma ----------

    /// <summary>Identificador del juego en Android (unico en Google Play; se puede cambiar antes de publicar).</summary>
    public const string IdentificadorAndroid = "com.nkn505.posuying";

    // Lo que cada plataforma necesita para que el juego funcione alli. Se aplica
    // solo antes de cada build; desde el menu, para verlo en Project Settings.
    [MenuItem("Posuying/Multiplataforma/Preparar ajustes de plataformas")]
    public static void PrepararAjustes()
    {
        // Android: 64 bits (lo que pide Google Play), en horizontal y con Internet
        PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android, IdentificadorAndroid);
        PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.Android.forceInternetPermission = true;
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
        PlayerSettings.allowedAutorotateToPortrait = false;
        PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        PlayerSettings.allowedAutorotateToLandscapeLeft = true;
        PlayerSettings.allowedAutorotateToLandscapeRight = true;

        // Navegador: comprimido, y que se descomprima solo aunque el servidor web
        // no este configurado para ello (asi vale cualquier hosting, itch.io incluido)
        // Brotli comprime bastante mas que gzip: la web tiene que caber en archivos de
        // menos de 100 MB para poder subirla a GitHub (rama web, Vercel)
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Brotli;
        PlayerSettings.WebGL.decompressionFallback = true;
        // Instalable como app (PWA) en el iPhone y en Android: Assets/WebGLTemplates/PosuyingPWA
        PlayerSettings.WebGL.template = "PROJECT:PosuyingPWA";
        PlayerSettings.WebGL.dataCaching = false;   // ya lo guarda el ServiceWorker de la plantilla

        // Wwise ya esta integrado para Android, navegador y Linux: fuera el simbolo
        // del antiguo modo "sin Wwise" (por si alguien lo tiene aun en sus ajustes)
        PonerSimbolo(UnityEditor.Build.NamedBuildTarget.Android, SinWwise, false);
        PonerSimbolo(UnityEditor.Build.NamedBuildTarget.WebGL, SinWwise, false);

        // Que el juego siga corriendo (y la red viva) aunque la ventana o pestana pierda el foco
        PlayerSettings.runInBackground = true;

        PrepararNiebla();

        AssetDatabase.SaveAssets();
        Debug.Log("[Multiplataforma] Ajustes de Android, navegador y escritorio preparados.");
    }

    // Unity solo mete en la build los sombreadores con los tipos de niebla que se le digan. En
    // automatico mira los que traen guardados las escenas, y la del juego la pone Bruma.cs en
    // marcha: si no coinciden, en la build las cosas salen SIN niebla, recortadas contra un fondo
    // gris liso, y en el editor se ve bien. Paso de octubre a diciembre de 2026.
    private static void PrepararNiebla()
    {
        var ajustes = new SerializedObject(UnityEngine.Rendering.GraphicsSettings.GetGraphicsSettings());
        ajustes.FindProperty("m_FogStripping").intValue = 1;    // 0: automatico, 1: los que se marquen
        ajustes.FindProperty("m_FogKeepLinear").boolValue = false;
        ajustes.FindProperty("m_FogKeepExp").boolValue = false;
        ajustes.FindProperty("m_FogKeepExp2").boolValue = true; // FogMode.ExponentialSquared, la de Bruma.cs
        ajustes.ApplyModifiedPropertiesWithoutUndo();
    }

    public const string SinWwise = "POSUYING_SIN_WWISE";

    /// <summary>Tamano maximo de textura en las builds de movil y navegador.</summary>
    public const int TexturaMaximaMovil = 1024;

    /// <summary>
    /// En la web, aun menos: el archivo de datos tiene que quedar por debajo de
    /// 100 MB (limite de GitHub por archivo) y en una pantalla de movil apenas se nota.
    /// </summary>
    public const int TexturaMaximaWeb = 512;

    private static void PonerSimbolo(UnityEditor.Build.NamedBuildTarget objetivo, string simbolo, bool poner)
    {
        var lista = PlayerSettings.GetScriptingDefineSymbols(objetivo)
            .Split(';').Where(s => s.Length > 0 && s != simbolo).ToList();
        if (poner) lista.Add(simbolo);
        PlayerSettings.SetScriptingDefineSymbols(objetivo, string.Join(";", lista));
    }

    // ---------- Compilar ----------

    [MenuItem("Posuying/Multiplataforma/Compilar/Windows")] private static void CWindows() => CompilarConAviso("Windows");
    [MenuItem("Posuying/Multiplataforma/Compilar/Linux")] private static void CLinux() => CompilarConAviso("Linux");
    [MenuItem("Posuying/Multiplataforma/Compilar/Mac")] private static void CMac() => CompilarConAviso("Mac");
    [MenuItem("Posuying/Multiplataforma/Compilar/Android")] private static void CAndroid() => CompilarConAviso("Android");
    [MenuItem("Posuying/Multiplataforma/Compilar/Web (navegador)")] private static void CWeb() => CompilarConAviso("Web");

    private static void CompilarConAviso(string nombre)
    {
        string resultado = Compilar(nombre);
        Debug.Log("[Multiplataforma] " + resultado);
        EditorUtility.DisplayDialog("Multiplataforma", resultado, "Vale");
    }

    /// <summary>Hace la build de esa plataforma en Builds/&lt;nombre&gt;/ (o en "donde"). Devuelve como fue.</summary>
    public static string Compilar(string nombre, bool desarrollo = false, string donde = null)
    {
        var d = Buscar(nombre);
        if (!Instalado(d)) return nombre + ": falta el modulo. Instalalo en Unity Hub > Installs > Add modules.";

        // OJO: cambiar de plataforma ANTES de compilar. Si se compila para web o movil con el
        // editor puesto en Windows, URP descarta shaders mirando los ajustes de Windows y Unity
        // los filtra con los de la otra plataforma: el del posprocesado (UberPost) se queda sin
        // ninguna variante y el juego sale con la pantalla lisa.
        if (EditorUserBuildSettings.activeBuildTarget != d.objetivo &&
            !EditorUserBuildSettings.SwitchActiveBuildTarget(d.grupo, d.objetivo))
            return nombre + ": Unity no ha podido cambiar a esa plataforma.";

        PrepararAjustes();
        // <carpeta del proyecto>/Builds/<plataforma>, p. ej. D:\Windows\ProyectosUnity\Posuying\Builds\Android
        string proyecto = Directory.GetParent(Application.dataPath).FullName;
        string carpeta = donde ?? Path.Combine(proyecto, "Builds", nombre);
        string ruta = d.archivo == "" ? carpeta : Path.Combine(carpeta, d.archivo);

        var escenas = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        // En la web delante va la escena que descarga los bancos de sonido (ver BancosWeb)
        if (d.objetivo == BuildTarget.WebGL)
        {
            string error = PrepararBancosWeb();
            if (error != null) return nombre + ": " + error;
            escenas = new[] { EscenaArranqueWeb }.Concat(escenas).ToArray();
        }
        var opciones = new BuildPlayerOptions
        {
            scenes = escenas,
            locationPathName = ruta,
            target = d.objetivo,
            targetGroup = d.grupo,
            options = desarrollo ? BuildOptions.Development : BuildOptions.None,
        };

        // Movil y navegador: texturas como mucho de 1024 px y en ASTC (lo que usan
        // iPhone y Android). Muchas texturas de los modelos comprados son de 4096 px
        // (21 MB cada una): con ellas la web pesaba 423 MB y un iPhone no la abre.
        // Solo afecta a esta build: los archivos de las texturas y las builds de PC no cambian.
        bool ligera = d.objetivo == BuildTarget.WebGL || d.objetivo == BuildTarget.Android;
        int tamanoAntes = EditorUserBuildSettings.overrideMaxTextureSize;
        if (ligera)
        {
            EditorUserBuildSettings.overrideMaxTextureSize =
                d.objetivo == BuildTarget.WebGL ? TexturaMaximaWeb : TexturaMaximaMovil;
            if (d.objetivo == BuildTarget.WebGL) EditorUserBuildSettings.webGLBuildSubtarget = WebGLTextureSubtarget.ASTC;
            else EditorUserBuildSettings.androidBuildSubtarget = MobileTextureSubtarget.ASTC;
        }

        UnityEditor.Build.Reporting.BuildReport informe;
        try { informe = BuildPipeline.BuildPlayer(opciones); }
        finally { if (ligera) EditorUserBuildSettings.overrideMaxTextureSize = tamanoAntes; }
        var r = informe.summary;
        if (r.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
            return nombre + ": la build ha FALLADO (" + r.totalErrors + " errores). Mira la consola.";

        // Web: cada build con su propio guardado en el navegador (ver ServiceWorker.js)
        if (d.objetivo == BuildTarget.WebGL)
        {
            string sw = Path.Combine(carpeta, "ServiceWorker.js");
            if (File.Exists(sw))
                File.WriteAllText(sw, File.ReadAllText(sw).Replace("__BUILD__",
                    System.DateTime.UtcNow.ToString("yyyyMMddHHmm")));
        }

        return nombre + ": build lista en " + Path.GetFullPath(ruta) + " (" + (TamanoEnDisco(ruta) / (1024 * 1024)) +
               " MB, " + Mathf.RoundToInt((float)r.totalTime.TotalSeconds) + " s)";
    }

    // ---------- Sonido en la web ----------

    public const string EscenaArranqueWeb = "Assets/_Posuying/Escenas/Arranque/ArranqueWeb.unity";

    /// <summary>
    /// Deja lista la escena de arranque web y escribe en StreamingAssets la lista de
    /// bancos de Wwise que esa escena descarga. Devuelve un error, o null si todo bien.
    /// </summary>
    public static string PrepararBancosWeb()
    {
        // Los bancos de Web que genera Wwise (Unity los copia tal cual a StreamingAssets)
        string proyectoWwise = Path.GetDirectoryName(Path.GetFullPath(Path.Combine(Application.dataPath,
            AkWwiseEditorSettings.Instance.WwiseProjectPath)));
        string origen = Path.Combine(proyectoWwise, "GeneratedSoundBanks", "Web");
        if (!File.Exists(Path.Combine(origen, "Init.bnk")))
            return "no hay bancos de Wwise para Web en " + origen + ". Generalos en Wwise (plataforma Web).";

        var archivos = Directory.GetFiles(origen, "*", SearchOption.AllDirectories)
            .Where(f => f.EndsWith(".bnk") || f.EndsWith(".wem"))
            .Select(f => f.Substring(origen.Length + 1).Replace('\\', '/'))
            .OrderBy(f => f).ToList();

        // La version cambia si cambia cualquier banco: asi el navegador sabe si volver a descargarlos
        long huella = 17;
        foreach (var rel in archivos)
        {
            var info = new FileInfo(Path.Combine(origen, rel));
            huella = huella * 31 + rel.GetHashCode() + info.Length + info.LastWriteTimeUtc.Ticks;
        }

        Directory.CreateDirectory(Application.streamingAssetsPath);
        File.WriteAllText(Path.Combine(Application.streamingAssetsPath, BancosWeb.Manifiesto),
            huella.ToString("x") + "\n" + string.Join("\n", archivos) + "\n");

        if (!File.Exists(EscenaArranqueWeb)) CrearEscenaArranqueWeb();
        AssetDatabase.Refresh();
        return null;
    }

    // Escena minima: una camara en negro y el componente que descarga los bancos
    private static void CrearEscenaArranqueWeb()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(EscenaArranqueWeb));
        var escena = UnityEditor.SceneManagement.EditorSceneManager.NewScene(
            UnityEditor.SceneManagement.NewSceneSetup.EmptyScene, UnityEditor.SceneManagement.NewSceneMode.Additive);

        var camara = new GameObject("Camara");
        var cam = camara.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.055f, 0.067f, 0.078f);
        new GameObject("BancosWeb").AddComponent<BancosWeb>();
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(camara, escena);
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(GameObject.Find("BancosWeb"), escena);

        UnityEditor.SceneManagement.EditorSceneManager.SaveScene(escena, EscenaArranqueWeb);
        UnityEditor.SceneManagement.EditorSceneManager.CloseScene(escena, true);
    }

    // Lo que ocupa de verdad (ya comprimido), sea un archivo (.apk) o una carpeta (web, .app)
    private static long TamanoEnDisco(string ruta)
    {
        if (File.Exists(ruta)) return new FileInfo(ruta).Length;
        if (!Directory.Exists(ruta)) return 0;
        return Directory.GetFiles(ruta, "*", SearchOption.AllDirectories)
            .Where(f => !f.Contains("DoNotShip")).Sum(f => new FileInfo(f).Length);
    }
}
