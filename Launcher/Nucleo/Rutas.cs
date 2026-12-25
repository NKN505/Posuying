using System;
using System.IO;
using System.Reflection;

namespace Posuying.Launcher
{
    // Donde guarda cada cosa el launcher, y su registro de lo que hace.
    public static class Rutas
    {
        /// <summary>Lo del launcher (sesion, preferencias, registro). El juego va en su propia carpeta.</summary>
        public static string Datos = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PosuyingLauncher");

        public static string Preferencias => Path.Combine(Datos, "launcher.json");
        public static string Sesion => Path.Combine(Datos, "sesion.dat");
        public static string UltimaVersion => Path.Combine(Datos, "version.json");
        public static string Registro => Path.Combine(Datos, "launcher.log");

        /// <summary>El propio launcher.</summary>
        public static string Exe => Assembly.GetEntryAssembly().Location;
        public static Version Version => Assembly.GetEntryAssembly().GetName().Version;

        /// <summary>Donde vive el launcher: la carpeta de programas de este usuario. El juego puede ir en otra, y en otro disco.</summary>
        public static string Programa = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Posuying");

        // Accesos directos y "Aplicaciones instaladas"
        public static string Escritorio = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        public static string MenuInicio = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
        public static string ClaveDesinstalar = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\Posuying";

#if DEBUG
        /// <summary>Pruebas: todo a una carpeta aparte, sin tocar nada de este equipo.</summary>
        public static void Aislar(string raiz)
        {
            Datos = Path.Combine(raiz, "datos");
            Programa = Path.Combine(raiz, "programas", "Posuying");
            Escritorio = Path.Combine(raiz, "escritorio");
            MenuInicio = Path.Combine(raiz, "menu");
            ClaveDesinstalar = @"Software\PosuyingLauncherPruebas";
            PreferenciasJuego.Aislar();
            Directory.CreateDirectory(Escritorio);
            Directory.CreateDirectory(MenuInicio);
        }
#endif
    }

    public static class Registro
    {
        private static readonly object Cerrojo = new object();

        // OJO: aqui nunca van contrasenas, sesiones ni codigos
        public static void Apuntar(string texto)
        {
            try
            {
                lock (Cerrojo)
                {
                    Directory.CreateDirectory(Rutas.Datos);
                    var f = new FileInfo(Rutas.Registro);
                    if (f.Exists && f.Length > 512 * 1024) f.Delete();
                    File.AppendAllText(Rutas.Registro, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss ") + texto + Environment.NewLine);
                }
            }
            catch (Exception) { }   // sin registro se puede vivir
        }
    }
}
