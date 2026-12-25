using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace Posuying.Launcher
{
    // Las opciones graficas que se pueden dejar puestas antes de abrir el juego. Son las mismas
    // de Opciones > Graficos (Assets/_Posuying/Scripts/Ajustes/GameSettings.cs): si alli cambia
    // una clave o el orden de una lista, hay que cambiarlo tambien aqui.
    public static class Graficos
    {
        public class Perfil
        {
            public string nombre;
            public int calidad, bruma;
            public float escala, sombras;
        }

        // "Alto" es lo que trae el juego de fabrica
        public static readonly Perfil[] Perfiles =
        {
            new Perfil { nombre = "Bajo",  calidad = 0, escala = 0.7f, sombras = 20f, bruma = 1 },
            new Perfil { nombre = "Medio", calidad = 1, escala = 0.8f, sombras = 30f, bruma = 1 },
            new Perfil { nombre = "Alto",  calidad = 1, escala = 1f,   sombras = 50f, bruma = 2 },
            new Perfil { nombre = "Ultra", calidad = 1, escala = 1f,   sombras = 80f, bruma = 3 },
        };

        public static readonly int[] Fps = { -1, 30, 60, 75, 90, 120, 144, 0 };
        public static readonly string[] Brumas = { "Sin volumen", "Baja", "Media", "Alta" };

        public static int Ancho, Alto, LimiteFps, Bruma, Calidad;
        public static bool Completa;
        public static float Escala, Sombras;

        public static List<(int ancho, int alto)> Resoluciones { get; private set; }

        public static void Leer()
        {
            Resoluciones = ListaResoluciones();
            var pantalla = Resoluciones[Resoluciones.Count - 1];
            Ancho = PreferenciasJuego.Entero("opt_res_w", pantalla.ancho);
            Alto = PreferenciasJuego.Entero("opt_res_h", pantalla.alto);
            Completa = PreferenciasJuego.Entero("opt_fullscreen", 1) == 1;
            LimiteFps = PreferenciasJuego.Entero("opt_fps", -1);
            Calidad = PreferenciasJuego.Entero("opt_quality", 1);
            Bruma = Math.Max(0, Math.Min(3, PreferenciasJuego.Entero("opt_fog_quality", 2)));
            Escala = PreferenciasJuego.Decimal("opt_render_scale", 1f);
            Sombras = PreferenciasJuego.Decimal("opt_shadow_dist", 50f);
        }

        public static void Guardar()
        {
            PreferenciasJuego.Poner("opt_res_w", Ancho);
            PreferenciasJuego.Poner("opt_res_h", Alto);
            PreferenciasJuego.Poner("opt_fullscreen", Completa ? 1 : 0);
            PreferenciasJuego.Poner("opt_fps", LimiteFps);
            PreferenciasJuego.Poner("opt_quality", Calidad);
            PreferenciasJuego.Poner("opt_fog_quality", Bruma);
            PreferenciasJuego.Poner("opt_render_scale", Escala);
            PreferenciasJuego.Poner("opt_shadow_dist", Sombras);
        }

        /// <summary>El perfil que coincide con lo que hay puesto, o -1 si es una mezcla propia.</summary>
        public static int PerfilActual => Array.FindIndex(Perfiles, p =>
            p.calidad == Calidad && p.bruma == Bruma && Math.Abs(p.escala - Escala) < 0.01f && Math.Abs(p.sombras - Sombras) < 0.5f);

        public static void Poner(Perfil p)
        {
            Calidad = p.calidad;
            Bruma = p.bruma;
            Escala = p.escala;
            Sombras = p.sombras;
        }

        public static string TextoFps(int f) => f == -1 ? "VSync (monitor)" : f == 0 ? "Sin límite" : f + " FPS";

        // ---------- La grafica del equipo ----------

        /// <summary>La grafica con mas memoria (en un portatil hay dos) y cuanta tiene.</summary>
        public static (string nombre, long memoria) Tarjeta()
        {
            var lista = new List<(string, long)>();
            try
            {
                using (var k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}"))
                    foreach (string sub in k.GetSubKeyNames().Where(n => n.Length == 4 && n.All(char.IsDigit)))
                        try
                        {
                            using (var t = k.OpenSubKey(sub))
                            {
                                if (!(t?.GetValue("DriverDesc") is string nombre)) continue;
                                object m = t.GetValue("HardwareInformation.qwMemorySize") ?? t.GetValue("HardwareInformation.MemorySize");
                                long memoria = m is long l ? l : m is int i ? (uint)i : m is byte[] b && b.Length >= 4 ? BitConverter.ToUInt32(b, 0) : 0;
                                lista.Add((nombre, memoria));
                            }
                        }
                        catch (Exception) { }
            }
            catch (Exception) { }
            return lista.OrderByDescending(t => t.Item2).FirstOrDefault();
        }

        /// <summary>Un perfil para empezar, por la memoria de la grafica y lo grande que es la pantalla.</summary>
        public static int Recomendado(long memoria)
        {
            double gb = memoria / (double)(1L << 30);
            int p = gb < 2 ? 0 : gb < 3.5 ? 1 : gb < 7.5 ? 2 : 3;
            if (Resoluciones[Resoluciones.Count - 1].ancho >= 3800 && p > 0) p--;
            return p;
        }

        // ---------- Resoluciones de la pantalla ----------

        private static List<(int, int)> ListaResoluciones()
        {
            var lista = new List<(int ancho, int alto)>();
            var m = new DEVMODE { dmSize = (short)Marshal.SizeOf(typeof(DEVMODE)) };
            for (int i = 0; EnumDisplaySettings(null, i, ref m); i++)
                if (m.dmPelsWidth >= 800 && m.dmPelsHeight >= 600 && !lista.Contains((m.dmPelsWidth, m.dmPelsHeight)))
                    lista.Add((m.dmPelsWidth, m.dmPelsHeight));
            // La ultima, la de la pantalla ahora mismo
            if (EnumDisplaySettings(null, -1, ref m)) { lista.Remove((m.dmPelsWidth, m.dmPelsHeight)); lista.Sort(); lista.Add((m.dmPelsWidth, m.dmPelsHeight)); }
            if (lista.Count == 0) lista.Add((1280, 720));
            return lista;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool EnumDisplaySettings(string pantalla, int modo, ref DEVMODE datos);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct DEVMODE
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
            public short dmSpecVersion, dmDriverVersion, dmSize, dmDriverExtra;
            public int dmFields, dmPositionX, dmPositionY, dmDisplayOrientation, dmDisplayFixedOutput;
            public short dmColor, dmDuplex, dmYResolution, dmTTOption, dmCollate;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
            public short dmLogPixels;
            public int dmBitsPerPel, dmPelsWidth, dmPelsHeight, dmDisplayFlags, dmDisplayFrequency;
            public int dmICMMethod, dmICMIntent, dmMediaType, dmDitherType, dmReserved1, dmReserved2, dmPanningWidth, dmPanningHeight;
        }
    }
}
