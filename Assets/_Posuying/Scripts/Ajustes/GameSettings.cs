using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Todos los ajustes del juego, guardados en el equipo y aplicados al arrancar.
//
// Los valores viven en variables normales (no se leen de PlayerPrefs cada frame,
// que seria lento): se cargan una vez y se guardan al aplicar.
//
// OJO: el launcher de Windows lee y escribe los de graficos. Si cambias una de esas
// claves o el orden de una lista, cambiala tambien en Launcher/Nucleo/Graficos.cs.
public static class GameSettings
{
    // ---------- Claves de guardado ----------
    private const string KeyWidth = "opt_res_w";
    private const string KeyHeight = "opt_res_h";
    private const string KeyFullscreen = "opt_fullscreen";
    private const string KeyVSync = "opt_vsync";
    private const string KeyFps = "opt_fps";
    private const string KeyQuality = "opt_quality";
    private const string KeyShadowDistance = "opt_shadow_dist";
    private const string KeyRenderScale = "opt_render_scale";
    private const string KeyShowFps = "opt_show_fps";
    private const string KeyFogQuality = "opt_fog_quality";
    private const string KeyFogDensity = "opt_fog_density";
    private const string KeySensitivity = "opt_sensitivity";
    private const string KeyInvertY = "opt_invert_y";
    private const string KeyFov = "opt_fov";
    private const string KeyMaster = "opt_vol_master";
    private const string KeyMusic = "opt_vol_music";
    private const string KeySfx = "opt_vol_sfx";
    private const string KeyNpcs = "opt_npcs";
    private const string KeyNpcCount = "opt_npc_count";
    private const string KeyMinimap = "opt_minimap";
    private const string KeyMinimapRange = "opt_minimap_range";
    private const string KeyTips = "opt_tips";
    private const string KeyVoiceOn = "opt_voice_on";
    private const string KeyVoiceVol = "opt_vol_voice";
    private const string KeyMic = "opt_mic";
    private const string KeyGore = "opt_gore";
    private const string KeyTwitchCanal = "opt_twitch_canal";
    private const string KeyTwitchTono = "opt_twitch_tono";
    private const string KeyTwitchPuede = "opt_twitch_puede";

    // ---------- Valores disponibles ----------
    // Un unico control para los fotogramas: VSync y limite manual se excluyen
    // entre si (con VSync activo Unity ignora el limite), asi que van juntos.
    //   -1 = VSync (lo marca el monitor)    0 = sin limite
    public static readonly int[] FpsOptions = { -1, 30, 60, 75, 90, 120, 144, 0 };

    // ---------- Valores actuales ----------
    public static int TargetFps = -1;   // VSync por defecto
    public static int QualityLevel = 1;
    public static float ShadowDistance = 50f;
    public static float RenderScale = 1f;
    public static bool ShowFps = false;

    // Bruma (ver Bruma.cs). Calidad: 0 = sin volumen (solo la niebla de fondo),
    // 1 = baja, 2 = media, 3 = alta. Densidad: 0 = ligera, 1 = normal, 2 = espesa.
    public static int FogQuality = 2;
    public static int FogDensity = 1;
    public static readonly string[] FogQualityNames = { "Sin volumen", "Baja", "Media", "Alta" };
    public static readonly string[] FogDensityNames = { "Ligera", "Normal", "Espesa" };
    /// <summary>Por cuanto se multiplica la distancia a la que se ve, segun la densidad elegida.</summary>
    public static float FogVisibilityFactor => FogDensity <= 0 ? 1.35f : FogDensity == 1 ? 1f : 0.75f;

    public static float MouseSensitivity = 1f;
    public const float MinSensitivity = 0.05f;
    public const float MaxSensitivity = 5f;
    public static bool InvertY = false;
    public static float FieldOfView = 60f;

    public static float MasterVolume = 1f;
    public static float MusicVolume = 1f;
    public static float SfxVolume = 1f;

    // Supervivientes controlados por la maquina. Solo cuenta el ajuste del
    // anfitrion: es el servidor quien los crea.
    public static bool NpcsEnabled = false;
    public static int NpcCount = 3;

    // El minimapa es solo visual y local: cada jugador lo enciende o lo apaga
    // por su cuenta, a diferencia de los NPC, que dependen del anfitrion.
    public static bool MinimapEnabled = true;
    public static float MinimapRange = 40f;

    // Las teclas y los botones del mando estan en Controles (Opciones > Controles).
    // Estos atajos se conservan para el codigo que ya los usaba.
    public static KeyCode ChatKey => Controles.Tecla(Accion.Chat);
    public static KeyCode VoiceKey => Controles.Tecla(Accion.Voz);
    public static KeyCode PingKey => Controles.Tecla(Accion.Marcar);
    public static KeyCode DropKey => Controles.Tecla(Accion.Soltar);
    public static KeyCode UseKey => Controles.Tecla(Accion.Usar);
    public static KeyCode MeleeKey => Controles.Tecla(Accion.Golpe);
    // Usar el objeto elegido. Antes era la F, la misma tecla que la linterna:
    // curarse la encendia o la apagaba.
    // Consejos de controles al empezar cada partida
    public static bool ShowTips = true;

    // Chat de voz: cada jugador decide si lo usa y a que volumen oye a los demas
    public static bool VoiceEnabled = true;
    public static float VoiceVolume = 1f;
    // Nombre del microfono elegido. Vacio = el predeterminado del sistema.
    public static string MicDevice = "";

    // Sangre y desmembramiento, cada jugador lo suyo: 0 = nada, 1 = baja, 2 = alta.
    // Lo que le pasa al enemigo (se arrastra, pega menos) es igual en los tres.
    public static int Gore = 2;
    public static readonly string[] GoreNames = { "Desactivada", "Baja", "Alta" };

    // Twitch: lo ultimo que se eligio en la sala (ver ModoTwitch). Solo cuenta el anfitrion.
    public static string TwitchCanal = "";
    public static int TwitchTono = 1;      // TonoTwitch: suave, normal o cruel
    public static int TwitchPuede = 7;     // bits: votaciones, nombres y ordenes

    public static bool TwitchDePrueba;     // las pruebas automaticas no tocan lo del jugador

    public static void GuardarTwitch()
    {
        if (TwitchDePrueba) return;
        PlayerPrefs.SetString(KeyTwitchCanal, TwitchCanal);
        PlayerPrefs.SetInt(KeyTwitchTono, TwitchTono);
        PlayerPrefs.SetInt(KeyTwitchPuede, TwitchPuede);
        PlayerPrefs.Save();
    }

    // Avisa a quien dependa de un ajuste (camara del jugador, contador de FPS...)
    public static event System.Action Changed;

    private static bool _loaded;

    // ---------- Arranque ----------

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Initialize()
    {
        Load();
        ApplyAll();
        ApplySavedResolution();
    }

    public static void Load()
    {
        if (_loaded) return;

        TargetFps = PlayerPrefs.GetInt(KeyFps, -1);   // -1 = VSync
        // La primera vez, en movil y navegador se empieza con graficos bajos
        QualityLevel = PlayerPrefs.GetInt(KeyQuality, Plataforma.CalidadPorDefecto());
        ShadowDistance = PlayerPrefs.GetFloat(KeyShadowDistance, 50f);
        RenderScale = PlayerPrefs.GetFloat(KeyRenderScale, 1f);
        ShowFps = PlayerPrefs.GetInt(KeyShowFps, 0) == 1;
        FogQuality = Mathf.Clamp(PlayerPrefs.GetInt(KeyFogQuality, Plataforma.BrumaPorDefecto), 0, 3);
        FogDensity = Mathf.Clamp(PlayerPrefs.GetInt(KeyFogDensity, 1), 0, 2);

        MouseSensitivity = PlayerPrefs.GetFloat(KeySensitivity, 1f);
        InvertY = PlayerPrefs.GetInt(KeyInvertY, 0) == 1;
        FieldOfView = PlayerPrefs.GetFloat(KeyFov, 60f);

        MasterVolume = PlayerPrefs.GetFloat(KeyMaster, 1f);
        MusicVolume = PlayerPrefs.GetFloat(KeyMusic, 1f);
        SfxVolume = PlayerPrefs.GetFloat(KeySfx, 1f);

        NpcsEnabled = PlayerPrefs.GetInt(KeyNpcs, 0) == 1;
        NpcCount = PlayerPrefs.GetInt(KeyNpcCount, 3);

        MinimapEnabled = PlayerPrefs.GetInt(KeyMinimap, 1) == 1;
        MinimapRange = PlayerPrefs.GetFloat(KeyMinimapRange, 40f);

        ShowTips = PlayerPrefs.GetInt(KeyTips, 1) == 1;
        VoiceEnabled = PlayerPrefs.GetInt(KeyVoiceOn, 1) == 1;
        VoiceVolume = PlayerPrefs.GetFloat(KeyVoiceVol, 1f);
        MicDevice = PlayerPrefs.GetString(KeyMic, "");
        Gore = Mathf.Clamp(PlayerPrefs.GetInt(KeyGore, 2), 0, 2);

        TwitchCanal = PlayerPrefs.GetString(KeyTwitchCanal, "");
        TwitchTono = Mathf.Clamp(PlayerPrefs.GetInt(KeyTwitchTono, 1), 0, 2);
        TwitchPuede = PlayerPrefs.GetInt(KeyTwitchPuede, 7) & 7;

        _loaded = true;
    }

    public static void Save()
    {
        PlayerPrefs.SetInt(KeyFps, TargetFps);
        PlayerPrefs.SetInt(KeyQuality, QualityLevel);
        PlayerPrefs.SetFloat(KeyShadowDistance, ShadowDistance);
        PlayerPrefs.SetFloat(KeyRenderScale, RenderScale);
        PlayerPrefs.SetInt(KeyShowFps, ShowFps ? 1 : 0);
        PlayerPrefs.SetInt(KeyFogQuality, FogQuality);
        PlayerPrefs.SetInt(KeyFogDensity, FogDensity);

        PlayerPrefs.SetFloat(KeySensitivity, MouseSensitivity);
        PlayerPrefs.SetInt(KeyInvertY, InvertY ? 1 : 0);
        PlayerPrefs.SetFloat(KeyFov, FieldOfView);

        PlayerPrefs.SetFloat(KeyMaster, MasterVolume);
        PlayerPrefs.SetFloat(KeyMusic, MusicVolume);
        PlayerPrefs.SetFloat(KeySfx, SfxVolume);

        PlayerPrefs.SetInt(KeyNpcs, NpcsEnabled ? 1 : 0);
        PlayerPrefs.SetInt(KeyNpcCount, NpcCount);

        PlayerPrefs.SetInt(KeyMinimap, MinimapEnabled ? 1 : 0);
        PlayerPrefs.SetFloat(KeyMinimapRange, MinimapRange);

        PlayerPrefs.SetInt(KeyTips, ShowTips ? 1 : 0);
        PlayerPrefs.SetInt(KeyVoiceOn, VoiceEnabled ? 1 : 0);
        PlayerPrefs.SetFloat(KeyVoiceVol, VoiceVolume);
        PlayerPrefs.SetString(KeyMic, MicDevice);
        PlayerPrefs.SetInt(KeyGore, Gore);

        PlayerPrefs.Save();
    }

    // Volumen en vivo, para los sliders: se aplica al instante sin pasar por
    // APLICAR. Queda guardado en PlayerPrefs solo en memoria (SetFloat es barato
    // y se puede llamar en cada frame del arrastre); a disco se escribe al soltar
    // el slider con PlayerPrefs.Save(), y Unity lo hace tambien al cerrar el juego.
    // Tiene que quedar en PlayerPrefs y no solo en la variable: el menu llama a
    // Load() al cambiar de sub-pestana y, si no, el valor volveria al anterior.
    public static void ApplyVolumes()
    {
        PlayerPrefs.SetFloat(KeyMaster, MasterVolume);
        PlayerPrefs.SetFloat(KeyMusic, MusicVolume);
        PlayerPrefs.SetFloat(KeySfx, SfxVolume);
        PlayerPrefs.SetFloat(KeyVoiceVol, VoiceVolume);
        PlayerPrefs.SetInt(KeyVoiceOn, VoiceEnabled ? 1 : 0);

        // La musica y los efectos leen su variable cada frame; el general va por
        // el AudioListener
        AudioListener.volume = MasterVolume;
    }

    // Sensibilidad en vivo, igual que el volumen: el jugador la lee cada frame,
    // aqui solo se deja guardada (a disco, al soltar el slider).
    public static void ApplySensitivity()
    {
        MouseSensitivity = Mathf.Clamp(MouseSensitivity, MinSensitivity, MaxSensitivity);
        PlayerPrefs.SetFloat(KeySensitivity, MouseSensitivity);
    }

    // Cambia al microfono anterior (-1) o siguiente (+1) de los enchufados.
    // La lista da la vuelta y empieza por "predeterminado del sistema".
    public static void StepMic(int direction)
    {
        string[] devices = Microfonos;
        int index = System.Array.IndexOf(devices, MicDevice);   // -1 = predeterminado
        int count = devices.Length + 1;
        int next = ((index + 1 + direction) % count + count) % count - 1;

        MicDevice = next < 0 ? "" : devices[next];
        PlayerPrefs.SetString(KeyMic, MicDevice);
        PlayerPrefs.Save();
    }

    // Lo que se ensena en Opciones. Si el elegido ya no esta enchufado se avisa:
    // mientras tanto se usa el predeterminado.
    public static string MicLabel()
    {
        if (!Plataforma.HayChatDeVoz) return "No disponible en " + Plataforma.Nombre;
        if (Microfonos.Length == 0) return "No hay microfonos";
        if (string.IsNullOrEmpty(MicDevice)) return "Predeterminado del sistema";
        if (System.Array.IndexOf(Microfonos, MicDevice) < 0) return MicDevice + " (desconectado)";
        return MicDevice;
    }

    // El navegador no tiene la clase Microphone de Unity
    private static string[] Microfonos =>
#if UNITY_WEBGL && !UNITY_EDITOR
        new string[0];
#else
        Microphone.devices;
#endif

    // Las teclas se guardan en cuanto se eligen, sin pasar por APLICAR
    public static void SaveKeys()
    {
        PlayerPrefs.SetInt(KeyTips, ShowTips ? 1 : 0);
        PlayerPrefs.Save();
    }

    // Nombre legible de una tecla para la interfaz
    public static string KeyLabel(KeyCode key) => Controles.NombreTecla(key);

    // Guarda y aplica de golpe (lo llama el boton APLICAR del menu)
    public static void SaveAndApply()
    {
        Save();
        ApplyAll();
    }

    public static void ApplyAll()
    {
        // Calidad primero: puede cambiar el perfil de render que tocamos despues
        if (QualityLevel >= 0 && QualityLevel < QualitySettings.names.Length)
            QualitySettings.SetQualityLevel(QualityLevel, true);

        AplicarFps();

        // En URP la distancia de sombras y la escala viven en el perfil, no en QualitySettings
        UniversalRenderPipelineAsset urp =
            (QualitySettings.renderPipeline ?? GraphicsSettings.defaultRenderPipeline)
            as UniversalRenderPipelineAsset;

        if (urp != null)
        {
            urp.shadowDistance = ShadowDistance;
            urp.renderScale = RenderScale;
        }

        AudioListener.volume = MasterVolume;

        Changed?.Invoke();
    }

    // Sin limite de fotogramas la GPU se queda al 100% sin motivo.
    // Con vSyncCount > 0 Unity ignora targetFrameRate, por eso son excluyentes.
    private static void AplicarFps()
    {
        bool useVSync = TargetFps == -1 && !_segundoPlano;
        QualitySettings.vSyncCount = useVSync ? 1 : 0;
        int fps = (useVSync || TargetFps <= 0) ? -1 : TargetFps;
        if (_segundoPlano) fps = fps <= 0 ? FpsSegundoPlano : Mathf.Min(fps, FpsSegundoPlano);
        Application.targetFrameRate = fps;
    }

    // ---------- Segundo plano ----------
    // Con la ventana detras de otra no hace falta dibujar tanto. No baja de 30: el
    // anfitrion sigue llevando la partida de los demas a ese ritmo.

    private const int FpsSegundoPlano = 30;
    private static bool _segundoPlano;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void VigilarSegundoPlano()
    {
        _segundoPlano = false;
        if (Application.isEditor || Application.isMobilePlatform) return;
        if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-medir") >= 0) return;
        if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-medirhorda") >= 0) return;
        Application.focusChanged -= AlCambiarFoco;
        Application.focusChanged += AlCambiarFoco;
    }

    private static void AlCambiarFoco(bool delante)
    {
        if (_segundoPlano == !delante) return;
        _segundoPlano = !delante;
        AplicarFps();
    }

    // ---------- Resolucion (aparte: no se toca al aplicar el resto) ----------

    private static List<Vector2Int> _resolutions;

    public static List<Vector2Int> Resolutions
    {
        get
        {
            if (_resolutions == null) BuildResolutionList();
            return _resolutions;
        }
    }

    private static void BuildResolutionList()
    {
        _resolutions = new List<Vector2Int>();

        foreach (Resolution r in Screen.resolutions)
        {
            Vector2Int size = new Vector2Int(r.width, r.height);
            if (!_resolutions.Contains(size))
                _resolutions.Add(size);
        }

        if (_resolutions.Count == 0)
            _resolutions.Add(new Vector2Int(Screen.width, Screen.height));
    }

    private static void ApplySavedResolution()
    {
        if (!Plataforma.EligeResolucion) return;     // movil y navegador: la pantalla la decide el sistema
        if (!PlayerPrefs.HasKey(KeyWidth)) return;   // primera vez: se deja lo del build

        Screen.SetResolution(
            PlayerPrefs.GetInt(KeyWidth),
            PlayerPrefs.GetInt(KeyHeight),
            ToMode(PlayerPrefs.GetInt(KeyFullscreen, 1) == 1));
    }

    public static void ApplyResolution(Vector2Int resolution, bool fullscreen)
    {
        if (!Plataforma.EligeResolucion) return;
        PlayerPrefs.SetInt(KeyWidth, resolution.x);
        PlayerPrefs.SetInt(KeyHeight, resolution.y);
        PlayerPrefs.SetInt(KeyFullscreen, fullscreen ? 1 : 0);
        PlayerPrefs.Save();

        Screen.SetResolution(resolution.x, resolution.y, ToMode(fullscreen));
    }

    private static FullScreenMode ToMode(bool fullscreen) =>
        fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;

    public static int IndexOfCurrentResolution()
    {
        Vector2Int current = new Vector2Int(
            PlayerPrefs.GetInt(KeyWidth, Screen.width),
            PlayerPrefs.GetInt(KeyHeight, Screen.height));

        int index = Resolutions.IndexOf(current);
        return index >= 0 ? index : Resolutions.Count - 1;
    }

    public static bool SavedFullscreen =>
        PlayerPrefs.GetInt(KeyFullscreen, Screen.fullScreen ? 1 : 0) == 1;

    // ---------- Textos para la interfaz ----------

    public static string FpsLabel(int fps)
    {
        if (fps == -1) return "VSync (monitor)";
        if (fps <= 0) return "Sin límite";
        return fps + " FPS";
    }
    public static string OnOff(bool value) => value ? "Activado" : "Desactivado";
    public static string Percent(float value) => Mathf.RoundToInt(value * 100f) + "%";
}
